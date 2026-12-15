using System.Security.Cryptography;
using System.Text;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Data.Sqlite;
using MultiScala.Api;
using MultiScala.Infrastructure.Backups;
using MultiScala.Infrastructure.Pdf;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
    WebRootPath = WebRootLocator.Resolve(AppContext.BaseDirectory)
});
var listenerOptions = ServerListenerOptions.FromEnvironment();
if (listenerOptions.DualListenerEnabled)
{
    builder.WebHost.ConfigureKestrel(server =>
    {
        server.Listen(IPAddress.Loopback, listenerOptions.AdminPort!.Value);
        server.Listen(IPAddress.Parse(listenerOptions.PublicBindAddress), listenerOptions.PublicPort!.Value);
    });
}
builder.Services.Configure<JsonOptions>(options => options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);
builder.Services.AddSingleton<AppConfiguration>();
builder.Services.AddSingleton<AppStore>();
builder.Services.AddSingleton<SystemFileInventory>();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddSingleton(listenerOptions);

var app = builder.Build();
var databaseRequestGate = new SemaphoreSlim(1, 1);
var restoreChallenges = new System.Collections.Concurrent.ConcurrentDictionary<string, (string BackupId, string ChallengeHash, DateTimeOffset ExpiresAt)>(StringComparer.Ordinal);
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "/";
    var isPublicListener = listenerOptions.DualListenerEnabled && context.Connection.LocalPort == listenerOptions.PublicPort;
    var allowed = isPublicListener
        ? ListenerSurfacePolicy.AllowsPublicRequest(context.Request.Method, path)
        : ListenerSurfacePolicy.AllowsDesktopListenerRequest(context.Request.Method, path);
    if (!allowed)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});
app.Use(async (context, next) =>
{
    if (!(context.Request.Path.Value ?? "").StartsWith("/api/", StringComparison.Ordinal))
    {
        await next();
        return;
    }
    await databaseRequestGate.WaitAsync(context.RequestAborted);
    try { await next(); }
    finally { databaseRequestGate.Release(); }
});
app.UseDefaultFiles();
app.UseStaticFiles();

const string CookieName = "multiscala_session";
var Version = typeof(AppStore).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
    .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion
    ?? typeof(AppStore).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

app.MapGet("/api/status", (AppStore store) => Results.Ok(new { configured = store.IsConfigured(), version = Version }));
app.MapGet("/api/admin/database/schema-version", (HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized()
        : user.Role is not ("Master" or "Administrator") ? Results.StatusCode(StatusCodes.Status403Forbidden)
        : Results.Ok(new { databaseSchemaVersion = store.GetCurrentDatabaseSchemaVersion() });
});
app.MapGet("/api/public/version", () => Results.Ok(new { version = Version.Split('+', 2)[0] }));

app.MapPost("/api/setup", (SetupRequest request, HttpContext context, AppStore store) =>
{
    if (store.IsConfigured()) return Results.Conflict(new { error = "O MultiScala já foi configurado." });
    try
    {
        var user = store.CreateInitialMaster(request.MasterName, request.Password, request.CompanyName, request.DatabasePath);
        var token = NewToken();
        store.CreateSession(user, token);
        SetSessionCookie(context, token);
        return Results.Ok(new { ok = true, user = new UserDto(user.Id, user.Username, user.Role), companyName = request.CompanyName.Trim() });
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (InvalidOperationException exception) { return Results.Conflict(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode is 19 or 2067) { return Results.Conflict(new { error = "Já existe uma conta ou registro incompatível no banco selecionado." }); }
    catch (IOException) { return Results.Problem("Não foi possível criar o banco no diretório selecionado.", statusCode: 500); }
});

app.MapPost("/api/setup/database/inspect", (DatabasePathRequest request, AppStore store) =>
{
    if (store.IsConfigured()) return Results.Conflict(new { error = "A inspeção sem autenticação só está disponível antes de configurar uma conta Master." });
    return Results.Ok(store.InspectDatabasePath(request.DatabasePath));
});

app.MapPost("/api/setup/database/select", (DatabasePathRequest request, AppStore store) =>
{
    if (store.IsConfigured()) return Results.Conflict(new { error = "A seleção sem autenticação só está disponível antes de configurar uma conta Master." });
    try { return Results.Ok(store.SelectDatabaseDuringSetup(request.DatabasePath)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message, validation = store.InspectDatabasePath(request.DatabasePath) }); }
    catch (InvalidOperationException exception) { return Results.Conflict(new { error = exception.Message }); }
    catch (IOException) { return Results.Problem("Não foi possível salvar a seleção do banco.", statusCode: 500); }
});

app.MapPost("/api/master/database/select", (DatabasePathRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    try
    {
        var selection = store.SelectDatabaseAsMaster(request.DatabasePath, user);
        ClearSessionCookie(context);
        return Results.Ok(selection);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message, validation = store.InspectDatabasePath(request.DatabasePath) }); }
    catch (UnauthorizedAccessException) { return Forbidden(); }
    catch (IOException) { return Results.Problem("Não foi possível salvar a seleção do banco; o caminho anterior foi preservado.", statusCode: 500); }
    catch (SqliteException) { return Results.Problem("Não foi possível finalizar a troca do banco; a configuração anterior foi restaurada.", statusCode: 503); }
});

app.MapPost("/api/auth/login", (LoginRequest request, HttpContext context, AppStore store, LoginThrottle throttle) =>
{
    var throttleKey = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.Password)) return Results.Json(new { error = "Informe usuário e senha." }, statusCode: 400);
    if (throttle.IsLocked(throttleKey)) return Results.Json(new { error = "Muitas tentativas. Aguarde 10 minutos antes de tentar novamente." }, statusCode: 429);
    try
    {
        var passwordHash = store.GetPasswordHash(request.Username ?? "");
        if (passwordHash is null || !PasswordHash.Verify(request.Password ?? "", passwordHash))
        {
            throttle.Failure(throttleKey);
            return Results.Json(new { error = "Usuário ou senha inválidos." }, statusCode: 401);
        }
        var user = store.GetUser(request.Username!);
        if (user is null)
        {
            throttle.Failure(throttleKey);
            return Results.Json(new { error = "Usuário ou senha inválidos." }, statusCode: 401);
        }
        throttle.Success(throttleKey);
        var token = NewToken();
        store.CreateSession(user, token);
        SetSessionCookie(context, token);
        return Results.Ok(new { ok = true, user = new UserDto(user.Id, user.Username, user.Role) });
    }
    catch (SqliteException) { return Results.Problem("O banco configurado não está disponível.", statusCode: 503); }
});

app.MapGet("/api/auth/me", (HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(new UserDto(user.Id, user.Username, user.Role));
});

app.MapPost("/api/auth/logout", (HttpContext context, AppStore store) =>
{
    store.RevokeSession(context.Request.Cookies[CookieName]);
    context.Response.Cookies.Delete(CookieName, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/", Secure = context.Request.IsHttps });
    return Results.NoContent();
});

app.MapGet("/api/company", (HttpContext context, AppStore store) => CurrentUser(context, store) is null ? Results.Unauthorized() : Results.Ok(new { companyName = store.GetCompanyName(), logoUrl = store.GetCompanyLogoFileName() is null ? null : "/api/company/logo" }));
app.MapGet("/api/company/logo", (HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    if (CurrentUser(context, store) is null) return Results.Unauthorized();
    var fileName = store.GetCompanyLogoFileName();
    if (fileName is null) return Results.NotFound();
    var path = Path.Combine(configuration.GetManagedAssetDirectory(), fileName);
    if (!File.Exists(path)) return Results.NotFound();
    context.Response.Headers.CacheControl = "no-store";
    return Results.File(path, fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");
});
app.MapPut("/api/master/company/logo", async (HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    var contentType = context.Request.ContentType?.Split(';', 2)[0].Trim().ToLowerInvariant();
    if (contentType is not ("image/png" or "image/jpeg")) return Results.BadRequest(new { error = "Envie a imagem como PNG ou JPEG." });
    const int limit = 2 * 1024 * 1024;
    if (context.Request.ContentLength is > limit) return Results.BadRequest(new { error = "A logomarca deve ter no máximo 2 MiB." });
    await using var buffer = new MemoryStream();
    var chunk = new byte[16 * 1024];
    int read;
    while ((read = await context.Request.Body.ReadAsync(chunk, context.RequestAborted)) > 0)
    {
        if (buffer.Length + read > limit) return Results.BadRequest(new { error = "A logomarca deve ter no máximo 2 MiB." });
        await buffer.WriteAsync(chunk.AsMemory(0, read), context.RequestAborted);
    }
    var bytes = buffer.ToArray();
    var isPng = bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
    var isJpeg = bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff;
    if (bytes.Length == 0 || (contentType == "image/png" && !isPng) || (contentType == "image/jpeg" && !isJpeg))
        return Results.BadRequest(new { error = "O conteúdo não corresponde a uma imagem PNG/JPEG válida." });
    if (isPng)
    {
        try
        {
            _ = new SchedulePdfExportService().Render(new SchedulePdfDocument("MultiScala", 2026, 1, null, "draft", true, [], CompanyLogoPng: bytes), SchedulePdfFormat.Matrix);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or EndOfStreamException or OverflowException)
        {
            return Results.BadRequest(new { error = "O arquivo PNG está corrompido ou usa dimensões/formato não suportados." });
        }
    }
    else if (!IsStructurallyValidJpeg(bytes))
        return Results.BadRequest(new { error = "O arquivo JPEG está incompleto ou corrompido." });
    var extension = isPng ? ".png" : ".jpg";
    var fileName = $"company-logo-{Guid.NewGuid():N}{extension}";
    var directory = configuration.GetManagedAssetDirectory();
    Directory.CreateDirectory(directory);
    var destination = Path.Combine(directory, fileName);
    var temporary = destination + ".tmp";
    try
    {
        await File.WriteAllBytesAsync(temporary, bytes, context.RequestAborted);
        File.Move(temporary, destination);
        var oldName = store.GetCompanyLogoFileName();
        store.SetCompanyLogoFileName(fileName, user);
        if (oldName is not null && oldName != fileName) try { File.Delete(Path.Combine(directory, oldName)); } catch (IOException) { }
    }
    catch
    {
        try { File.Delete(temporary); } catch (IOException) { }
        try { File.Delete(destination); } catch (IOException) { }
        throw;
    }
    return Results.Ok(new CompanyLogoDto("/api/company/logo", contentType!, bytes.Length));
});
app.MapDelete("/api/master/company/logo", (HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    var fileName = store.GetCompanyLogoFileName();
    store.ClearCompanyLogo(user);
    if (fileName is not null) try { File.Delete(Path.Combine(configuration.GetManagedAssetDirectory(), fileName)); } catch (IOException) { }
    return Results.NoContent();
});
app.MapPut("/api/master/company", (CompanyUpdateRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    try
    {
        store.SetCompanyName(request.CompanyName, user);
        return Results.Ok(new { companyName = store.GetCompanyName() });
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
});
// Master-only: returns a fresh inventory of MultiScala installation and managed-data file paths.
app.MapGet("/api/master/file-inventory", (HttpContext context, AppStore store, SystemFileInventory inventory) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : user.Role != "Master" ? Forbidden() : Results.Ok(inventory.GetSnapshot());
});
app.MapGet("/api/master/admins", (HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : user.Role != "Master" ? Forbidden() : Results.Ok(store.ListAdministratorAccounts());
});
app.MapPost("/api/master/admins", (AdminCreateRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    try { return Results.Created("/api/master/admins", store.CreateAdministrator(request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode is 19 or 2067) { return Results.Conflict(new { error = "Já existe uma conta com esse nome de usuário." }); }
});
app.MapPut("/api/master/admins/{id}", (string id, AdminActiveUpdate request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    return store.SetAdministratorActive(id, request.Active, user) ? Results.NoContent() : Results.NotFound();
});
app.MapPut("/api/master/admins/{id}/password", (string id, AdminPasswordUpdate request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    try { return store.ResetAdministratorPassword(id, request.NewPassword, user) ? Results.NoContent() : Results.NotFound(); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
});
app.MapGet("/api/network", (HttpContext context, AppStore store, ServerListenerOptions listeners) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    var publicUrls = listeners.PublicPort is { } publicPort
        ? GetPrivateIpv4Addresses().Select(address => $"http://{address}:{publicPort}/public").ToArray()
        : Array.Empty<string>();
    return Results.Ok(new
    {
        dualListenerEnabled = listeners.DualListenerEnabled,
        adminBinding = listeners.DualListenerEnabled ? "127.0.0.1" : null,
        adminPort = listeners.AdminPort ?? context.Connection.LocalPort,
        publicBinding = listeners.DualListenerEnabled ? listeners.PublicBindAddress : null,
        publicPort = listeners.PublicPort,
        publicPath = "/public",
        publicUrls
    });
});

app.MapGet("/api/departments", (HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListDepartments());
});
app.MapPost("/api/departments", (DepartmentRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/departments", store.AddDepartment(request.Name, user, request.ContractWeeklyMinutes)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Já existe um setor com esse nome." }); }
});
app.MapPut("/api/departments/{id}", (string id, DepartmentUpdate request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var result = store.UpdateDepartment(id, request.Name, request.Active, user, request.ContractWeeklyMinutes);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Já existe um setor com esse nome." }); }
});
app.MapDelete("/api/departments/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    return store.DeactivateDepartment(id, user) ? Results.NoContent() : Results.NotFound();
});

app.MapGet("/api/employees", (HttpContext context, string? departmentId, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListEmployees(departmentId));
});
app.MapPost("/api/employees", (EmployeeRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/employees", store.AddEmployee(request.Name, request.DepartmentId, request.WeeklyMinutes ?? store.GetSchedulingConfig().WeeklyMinutes, user, request.GroupId, request.SubgroupId, request.ContractWeeklyMinutes, request.EmploymentStartDate, request.EmploymentEndDate, request.SundayGroupId)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.BadRequest(new { error = "O setor indicado não existe ou há dados incompatíveis." }); }
});
app.MapPut("/api/employees/{id}", (string id, EmployeeUpdate request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var result = store.UpdateEmployee(id, request.Name, request.DepartmentId, request.WeeklyMinutes, request.Active, user, request.GroupId, request.SubgroupId, request.ContractWeeklyMinutes, request.EmploymentStartDate, request.EmploymentEndDate, request.SundayGroupId);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.BadRequest(new { error = "O setor indicado não existe ou há dados incompatíveis." }); }
});
app.MapDelete("/api/employees/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    return store.DeactivateEmployee(id, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/employees/{id}/hours-exceptions", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListEmployeeHoursExceptions(id));
});
app.MapPut("/api/employees/{id}/hours-exceptions/{date}", (string id, string date, EmployeeHoursExceptionRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Ok(store.SaveEmployeeHoursException(id, date, request.WeeklyMinutes, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
});
app.MapDelete("/api/employees/{id}/hours-exceptions/{date}", (string id, string date, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return store.DeleteEmployeeHoursException(id, date, user) ? Results.NoContent() : Results.NotFound(); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
});

app.MapGet("/api/scheduling/config", (HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.GetSchedulingConfig());
});
app.MapPut("/api/scheduling/config", (SchedulingConfigUpdate request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Ok(store.SaveSchedulingConfig(request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
});
app.MapGet("/api/groups", (string? departmentId, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListWorkGroups(departmentId));
});
app.MapPost("/api/groups", (WorkGroupRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/groups", store.AddWorkGroup(request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Grupo duplicado ou setor incompatível." }); }
});
app.MapPut("/api/groups/{id}", (string id, WorkGroupRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var result = store.UpdateWorkGroup(id, request, user);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Grupo duplicado ou setor incompatível." }); }
});
app.MapDelete("/api/groups/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : store.DeleteWorkGroup(id, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/sunday-groups", (string? departmentId, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListSundayGroups(departmentId));
});
app.MapPost("/api/sunday-groups", (SundayGroupRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/sunday-groups", store.AddSundayGroup(request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Grupo domingo duplicado ou setor incompatível." }); }
});
app.MapPut("/api/sunday-groups/{id}", (string id, SundayGroupRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var result = store.UpdateSundayGroup(id, request, user);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Grupo domingo duplicado ou setor incompatível." }); }
});
app.MapDelete("/api/sunday-groups/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : store.DeleteSundayGroup(id, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/groups/{groupId}/subgroups", (string groupId, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListSubgroups(groupId));
});
app.MapPost("/api/groups/{groupId}/subgroups", (string groupId, SubgroupRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created($"/api/groups/{groupId}/subgroups", store.AddSubgroup(groupId, request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Subgrupo duplicado ou incompatível." }); }
});
app.MapPut("/api/subgroups/{id}", (string id, SubgroupRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var result = store.UpdateSubgroup(id, request, user);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Subgrupo duplicado ou incompatível." }); }
});
app.MapDelete("/api/subgroups/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : store.DeleteSubgroup(id, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/absence-categories", (bool? includeInactive, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListAbsenceCategories(includeInactive ?? true));
});
app.MapPost("/api/absence-categories", (AbsenceCategoryRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/absence-categories", store.AddAbsenceCategory(request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Nome ou sigla de categoria já cadastrado." }); }
});
app.MapPut("/api/absence-categories/{id}", (string id, AbsenceCategoryRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var result = store.UpdateAbsenceCategory(id, request, user);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Nome ou sigla de categoria já cadastrado." }); }
});
app.MapDelete("/api/absence-categories/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : store.DeleteAbsenceCategory(id, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/availability", (string? employeeId, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListAvailability(employeeId));
});
app.MapPost("/api/availability", (AvailabilityRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/availability", store.AddAvailability(request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.BadRequest(new { error = "Colaborador incompatível ou inativo." }); }
});
app.MapPut("/api/availability/{id}", (string id, AvailabilityRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var result = store.UpdateAvailability(id, request, user);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
});
app.MapDelete("/api/availability/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : store.DeleteAvailability(id, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/holidays", (int? year, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListHolidays(year));
});
app.MapPost("/api/holidays/national/import", (HolidayCatalogImportRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Ok(store.ImportNationalHolidays(request.Year, user)); }
    catch (ArgumentOutOfRangeException exception) { return Results.BadRequest(new { error = exception.Message }); }
});
app.MapPost("/api/holidays", (HolidayRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/holidays", store.AddHoliday(request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Já existe um feriado com esse nome nessa data." }); }
});
app.MapPut("/api/holidays/{id}", (string id, HolidayRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var result = store.UpdateHoliday(id, request, user);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Já existe um feriado com esse nome nessa data." }); }
});
app.MapDelete("/api/holidays/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : store.DeleteHoliday(id, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/employee-constraints", (string? employeeId, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListEmployeeConstraints(employeeId));
});
app.MapPost("/api/employee-constraints", (EmployeeConstraintRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/employee-constraints", store.AddEmployeeConstraint(request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "Essa relação já está configurada ou os colaboradores são incompatíveis." }); }
});
app.MapDelete("/api/employee-constraints/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : store.DeleteEmployeeConstraint(id, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/retroactive-rest", (string? employeeId, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListRetroactiveRestConfigs(employeeId));
});
app.MapPut("/api/retroactive-rest/{employeeId}", (string employeeId, RetroactiveRestRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Ok(store.SaveRetroactiveRestConfig(employeeId, request, user)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "A configuração de folga retroativa não pôde ser salva por conflito com o cadastro atual." }); }
});
app.MapDelete("/api/retroactive-rest/{employeeId}", (string employeeId, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : store.DeleteRetroactiveRestConfig(employeeId, user) ? Results.NoContent() : Results.NotFound();
});
app.MapGet("/api/audit", (int? limit, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    return user.Role == "Master" ? Results.Ok(store.ListAuditEvents(limit ?? 200)) : Forbidden();
});
app.MapPost("/api/master/backups", async (HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    try
    {
        var backup = await new DatabaseBackupService(store.DatabasePath, configuration.GetBackupDirectory()).CreateAsync(context.RequestAborted);
        store.RecordSystemAudit(user.Id, "backup.created", backup.Id, "Backup SQLite consistente criado.");
        return Results.Created($"/api/master/backups/{backup.Id}", new BackupInfoDto(backup.Id, backup.CreatedAtUtc, backup.SizeBytes));
    }
    catch (BackupOperationException exception) { return Results.Problem(exception.Message, statusCode: 500, extensions: new Dictionary<string, object?> { ["code"] = exception.Code }); }
});
app.MapGet("/api/master/backups", (HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    try
    {
        return Results.Ok(new DatabaseBackupService(store.DatabasePath, configuration.GetBackupDirectory()).List()
            .Select(backup => new BackupInfoDto(backup.Id, backup.CreatedAtUtc, backup.SizeBytes)).ToArray());
    }
    catch (BackupOperationException exception) { return Results.Problem(exception.Message, statusCode: 500, extensions: new Dictionary<string, object?> { ["code"] = exception.Code }); }
});
app.MapPost("/api/master/backups/{id}/verify", async (string id, HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    try
    {
        var result = await new DatabaseBackupService(store.DatabasePath, configuration.GetBackupDirectory()).VerifyAsync(id, context.RequestAborted);
        store.RecordSystemAudit(user.Id, "backup.verified", id, result.IsValid ? "Integridade validada." : "Integridade reprovada.");
        return Results.Ok(new BackupVerifyDto(result.IsValid, result.Result));
    }
    catch (BackupOperationException exception) { return Results.Problem(exception.Message, statusCode: 400, extensions: new Dictionary<string, object?> { ["code"] = exception.Code }); }
});
app.MapPost("/api/master/backups/{id}/restore-challenge", (string id, HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    var sessionToken = context.Request.Cookies[CookieName];
    if (string.IsNullOrWhiteSpace(sessionToken)) return Results.Unauthorized();
    var backups = new DatabaseBackupService(store.DatabasePath, configuration.GetBackupDirectory());
    if (!backups.List().Any(backup => backup.Id == id)) return Results.NotFound();
    var challenge = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    var expires = DateTimeOffset.UtcNow.AddMinutes(2);
    var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sessionToken + ":" + id)));
    restoreChallenges[key] = (id, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(challenge))), expires);
    return Results.Ok(new BackupRestoreChallengeDto(challenge, expires));
});
app.MapPost("/api/master/backups/{id}/restore", async (string id, BackupRestoreRequest request, HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (user.Role != "Master") return Forbidden();
    var sessionToken = context.Request.Cookies[CookieName];
    if (string.IsNullOrWhiteSpace(sessionToken) || string.IsNullOrWhiteSpace(request.Challenge)) return Results.Unauthorized();
    var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sessionToken + ":" + id)));
    if (!restoreChallenges.TryGetValue(key, out var issued) || issued.BackupId != id || issued.ExpiresAt <= DateTimeOffset.UtcNow) return Results.Conflict(new { error = "A confirmação expirou. Solicite um novo desafio." });
    var suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(request.Challenge));
    if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(issued.ChallengeHash), suppliedHash)) return Results.Conflict(new { error = "A confirmação não corresponde ao desafio emitido." });
    restoreChallenges.TryRemove(key, out _);
    try
    {
        SqliteConnection.ClearAllPools();
        var result = await new DatabaseBackupService(store.DatabasePath, configuration.GetBackupDirectory()).RestoreAsync(id, context.RequestAborted);
        SqliteConnection.ClearAllPools();
        store.InvalidateAllSessions();
        store.RecordSystemAudit(null, "backup.restored", id, $"Restauração solicitada por {user.Username}; backup pré-restauração {result.PreRestoreBackup.Id} preservado.");
        return Results.Ok(new BackupRestoreDto(true, result.PreRestoreBackup.Id));
    }
    catch (BackupOperationException exception) { return Results.Problem(exception.Message, statusCode: 409, extensions: new Dictionary<string, object?> { ["code"] = exception.Code }); }
});
app.MapGet("/api/schedules/{id}/pdf", (string id, string? format, bool? preview, HttpContext context, AppStore store, AppConfiguration configuration) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    var schedule = store.GetSchedule(id);
    if (schedule is null) return Results.NotFound();
    var previewRequested = preview == true;
    if (schedule.Status != "published" && !previewRequested) return Results.Conflict(new { error = "PDF de rascunho ou histórico exige preview=true." });
    if (!Enum.TryParse<SchedulePdfFormat>(format ?? "matrix", true, out var pdfFormat)) return Results.BadRequest(new { error = "Formato inválido. Use matrix ou calendar." });
    var occurrenceNotes = schedule.Status == "published" ? store.ListScheduleOccurrenceNotes(schedule.Id) : new Dictionary<(string EmployeeId, string Date), string>();
    var holidayLabels = store.ListScheduleHolidayLabels(schedule.Id);
    var entries = schedule.Entries.Select(entry =>
    {
        var note = occurrenceNotes.GetValueOrDefault((entry.EmployeeId, entry.Date));
        var holiday = holidayLabels.GetValueOrDefault(entry.Date);
        return new SchedulePdfEntry(DateOnly.ParseExact(entry.Date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), entry.EmployeeName, entry.Status, entry.StartTime, entry.EndTime,
            string.IsNullOrWhiteSpace(note) ? null : "A", string.IsNullOrWhiteSpace(note) ? null : note, holiday.Name);
    }).ToArray();
    var logoName = store.GetCompanyLogoFileName();
    var logoPath = logoName is not null && logoName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? Path.Combine(configuration.GetManagedAssetDirectory(), logoName) : null;
    var companyLogo = logoPath is not null && File.Exists(logoPath) ? File.ReadAllBytes(logoPath) : null;
    // The query flag authorizes exporting a non-published record. Only drafts
    // receive the draft watermark; closed records retain their historical status.
    var document = new SchedulePdfDocument(store.GetCompanyName() ?? "MultiScala", schedule.Year, schedule.Month, schedule.DepartmentName, schedule.Status, schedule.Status == "draft", entries, CompanyLogoPng: companyLogo);
    var pdf = new SchedulePdfExportService().Render(document, pdfFormat);
    var fileName = $"MultiScala-{schedule.Year:D4}-{schedule.Month:D2}-{pdfFormat.ToString().ToLowerInvariant()}.pdf";
    return Results.File(pdf, "application/pdf", fileName);
});

app.MapGet("/api/schedules", (HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    return user is null ? Results.Unauthorized() : Results.Ok(store.ListSchedules());
});
app.MapGet("/api/schedules/{id}", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    var schedule = store.GetSchedule(id);
    return schedule is null ? Results.NotFound() : Results.Ok(schedule);
});
app.MapGet("/api/schedules/{id}/holidays", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    var labels = store.ListScheduleHolidayLabels(id);
    var result = labels.Select(kv => new ScheduleHolidayDto(kv.Key, kv.Value.Name, kv.Value.Kind)).OrderBy(h => h.Date).ToArray();
    return Results.Ok(result);
});
app.MapPatch("/api/schedules/{id}/entries/{entryId}", (string id, string entryId, ScheduleEntryUpdate request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var entry = store.UpdateScheduleEntry(id, entryId, request.Status, user, request.ShiftId);
        return entry is null ? Results.Conflict(new { error = "Entrada inexistente ou a escala não está em rascunho." }) : Results.Ok(new { entry });
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
});
app.MapPut("/api/schedules/{id}/entries/{entryId}/lock", (string id, string entryId, ScheduleEntryLockUpdate request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    var entry = store.SetScheduleEntryLock(id, entryId, request.IsLocked, user);
    return entry is null ? Results.Conflict(new { error = "Entrada inexistente ou escala não editável." }) : Results.Ok(new { entry });
});
app.MapPost("/api/schedules/{id}/validate", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    var validation = store.ValidateSchedule(id);
    return validation is null ? Results.NotFound() : Results.Ok(validation);
});
app.MapPost("/api/schedules/generate", (GenerateScheduleRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try { return Results.Created("/api/schedules", store.GenerateSchedule(request.Year, request.Month, request.DepartmentId, user, request.PatternOffset, context.RequestAborted)); }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (InvalidOperationException exception) { return Results.Conflict(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.BadRequest(new { error = "Setor inexistente ou conflito de integridade." }); }
});
app.MapPost("/api/schedules/{id}/proposals", (string id, ScheduleProposalRequest request, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var proposal = store.GenerateScheduleProposal(id, user, request.PatternOffset, context.RequestAborted);
        return proposal is null ? Results.NotFound() : Results.Created($"/api/schedules/{proposal.Id}", proposal);
    }
    catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
    catch (InvalidOperationException exception) { return Results.Conflict(new { error = exception.Message }); }
    catch (SqliteException exception) when (exception.SqliteErrorCode == 19) { return Results.Conflict(new { error = "A proposta não pôde ser persistida por conflito de integridade." }); }
});
app.MapPost("/api/schedules/{id}/publish", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    var result = store.PublishSchedule(id, user);
    if (result is null) return Results.NotFound();
    if (result.Closed) return Results.Conflict(new { error = "A escala foi encerrada e não pode ser publicada. Gere uma nova variação." });
    if (!result.Published)
        return Results.Conflict(new { error = result.AlreadyPublished ? "A escala já foi publicada e não pode ser editada." : "A escala contém problemas estruturais e não pode ser publicada.", validation = result.Validation });
    return Results.Ok(store.GetSchedule(id));
});
app.MapPost("/api/schedules/{id}/close", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    if (!store.CloseSchedule(id, user)) return Results.Conflict(new { error = "A escala já está encerrada ou não existe." });
    return Results.Ok(store.GetSchedule(id));
});
app.MapPost("/api/schedules/{id}/restore-draft", (string id, HttpContext context, AppStore store) =>
{
    var user = CurrentUser(context, store);
    if (user is null) return Results.Unauthorized();
    try
    {
        var schedule = store.RestoreSchedule(id, user);
        return schedule is null ? Results.Conflict(new { error = "Apenas uma escala publicada pode ser restaurada." }) : Results.Created($"/api/schedules/{schedule.Id}", schedule);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Conflict(new { error = exception.Message });
    }
});

app.MapMethods("/api/public/schedules/{year:int}/{month:int}", ["GET", "HEAD"], (int year, int month, AppStore store) =>
{
    if (year < 2000 || year > 2100 || month is < 1 or > 12) return Results.BadRequest(new { error = "Ano ou mês inválido." });
    if (!store.IsConfigured()) return Results.Ok(Array.Empty<ScheduleDto>());
    return Results.Ok(store.ListPublicSchedules(year, month));
});

app.MapMethods("/public", ["GET", "HEAD"], (HttpContext context, IWebHostEnvironment environment) =>
{
    if (!context.Request.Path.Value!.EndsWith('/')) return Results.Redirect("/public/");
    var publicIndex = Path.Combine(environment.WebRootPath, "public", "index.html");
    return File.Exists(publicIndex) ? Results.File(publicIndex, "text/html; charset=utf-8") : Results.NotFound();
});

app.MapFallbackToFile("index.html");
app.Run();

static AppUser? CurrentUser(HttpContext context, AppStore store) => store.FindSession(context.Request.Cookies["multiscala_session"]);

static IResult Forbidden() => Results.StatusCode(StatusCodes.Status403Forbidden);

static bool IsStructurallyValidJpeg(ReadOnlySpan<byte> bytes)
{
    if (bytes.Length < 32 || bytes[0] != 0xff || bytes[1] != 0xd8 || bytes[^2] != 0xff || bytes[^1] != 0xd9) return false;
    var offset = 2;
    var hasFrame = false;
    var hasScan = false;
    while (offset < bytes.Length - 2)
    {
        if (bytes[offset++] != 0xff) return false;
        while (offset < bytes.Length && bytes[offset] == 0xff) offset++;
        if (offset >= bytes.Length) return false;
        var marker = bytes[offset++];
        if (marker == 0xd9) return hasFrame && hasScan && offset == bytes.Length;
        if (marker == 0x00 || marker == 0xd8 || marker is >= 0xd0 and <= 0xd7 || marker == 0x01) return false;
        if (offset + 2 > bytes.Length) return false;
        var segmentLength = (bytes[offset] << 8) | bytes[offset + 1];
        if (segmentLength < 2 || offset + segmentLength > bytes.Length) return false;
        var isFrameMarker = marker is >= 0xc0 and <= 0xc3 or >= 0xc5 and <= 0xc7 or >= 0xc9 and <= 0xcb or >= 0xcd and <= 0xcf;
        if (isFrameMarker)
        {
            if (segmentLength < 8) return false;
            var height = (bytes[offset + 3] << 8) | bytes[offset + 4];
            var width = (bytes[offset + 5] << 8) | bytes[offset + 6];
            if (width is < 1 or > 4096 || height is < 1 or > 4096 || (long)width * height > 4_000_000) return false;
            hasFrame = true;
        }
        offset += segmentLength;
        if (marker != 0xda) continue;
        hasScan = true;
        while (offset < bytes.Length - 1)
        {
            if (bytes[offset++] != 0xff) continue;
            var markerOffset = offset - 1;
            while (offset < bytes.Length && bytes[offset] == 0xff) offset++;
            if (offset >= bytes.Length) return false;
            var scanMarker = bytes[offset++];
            if (scanMarker == 0x00 || scanMarker is >= 0xd0 and <= 0xd7) continue;
            if (scanMarker == 0xd9) return hasFrame && offset == bytes.Length;
            // A second scan or table marker is valid in progressive JPEG; resume parsing at its marker.
            offset = markerOffset;
            break;
        }
    }
    return false;
}

static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

static void SetSessionCookie(HttpContext context, string token)
{
    context.Response.Cookies.Append("multiscala_session", token, new CookieOptions
    {
        HttpOnly = true,
        Secure = context.Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        IsEssential = true,
        MaxAge = TimeSpan.FromHours(12)
    });
}

static void ClearSessionCookie(HttpContext context) => context.Response.Cookies.Delete("multiscala_session", new CookieOptions
{
    HttpOnly = true,
    Secure = context.Request.IsHttps,
    SameSite = SameSiteMode.Strict,
    Path = "/"
});

static IEnumerable<IPAddress> GetPrivateIpv4Addresses()
{
    foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
    {
        if (networkInterface.OperationalStatus != OperationalStatus.Up || networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
        foreach (var unicast in networkInterface.GetIPProperties().UnicastAddresses)
        {
            var address = unicast.Address;
            if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) continue;
            var bytes = address.GetAddressBytes();
            var privateAddress = bytes[0] == 10 ||
                                 (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
                                 (bytes[0] == 192 && bytes[1] == 168);
            if (privateAddress) yield return address;
        }
    }
}

public partial class Program;
