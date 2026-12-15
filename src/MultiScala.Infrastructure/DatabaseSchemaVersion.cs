namespace MultiScala.Infrastructure;

/// <summary>Canonical current SQLite user_version shared by storage and backup compatibility checks.</summary>
public static class DatabaseSchemaVersion
{
    public const int Current = 18;
}

