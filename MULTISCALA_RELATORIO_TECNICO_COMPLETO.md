# MultiScala — Relatório Técnico Completo
> Versão do relatório: 2026-12-15 | Versão do software documentado: 0.3.0-rc2  
> Preparado para leitura por outro agente de IA sem acesso ao repositório.

---

## Sumário

1. [Visão geral do sistema](#1-visão-geral-do-sistema)
2. [Inventário completo de arquivos](#2-inventário-completo-de-arquivos)
3. [Arquitetura geral](#3-arquitetura-geral)
4. [Esquema de banco de dados](#4-esquema-de-banco-de-dados)
5. [Endpoints HTTP](#5-endpoints-http)
6. [Motor de geração de escalas](#6-motor-de-geração-de-escalas)
7. [Inventário de regras](#7-inventário-de-regras)
8. [Interface desktop (WinForms)](#8-interface-desktop-winforms)
9. [Frontend web administrativo](#9-frontend-web-administrativo)
10. [Página pública](#10-página-pública)
11. [Sistema de grupos, subgrupos e turnos](#11-sistema-de-grupos-subgrupos-e-turnos)
12. [Rodízio de domingo](#12-rodízio-de-domingo)
13. [Folga retroativa](#13-folga-retroativa)
14. [Implementação do regime 5×2](#14-implementação-do-regime-5×2)
15. [Cobertura operacional (dimensionamento)](#15-cobertura-operacional-dimensionamento)
16. [Edição manual de escalas](#16-edição-manual-de-escalas)
17. [Detecção de conflitos e apresentação](#17-detecção-de-conflitos-e-apresentação)
18. [Motor de resolução de conflitos](#18-motor-de-resolução-de-conflitos)
19. [Rascunhos vs escalas publicadas](#19-rascunhos-vs-escalas-publicadas)
20. [Exportação e documentos](#20-exportação-e-documentos)
21. [Usuários, permissões e segurança](#21-usuários-permissões-e-segurança)
22. [Servidor local e rede](#22-servidor-local-e-rede)
23. [Versionamento e distribuição](#23-versionamento-e-distribuição)
24. [Testes e qualidade](#24-testes-e-qualidade)
25. [Problemas arquiteturais](#25-problemas-arquiteturais)
26. [Catálogo de problemas conhecidos](#26-catálogo-de-problemas-conhecidos)
27. [Matrizes de dependência](#27-matrizes-de-dependência)
28. [Investigação de cenários operacionais](#28-investigação-de-cenários-operacionais)
29. [Índice de funções](#29-índice-de-funções)
30. [Índice de regras](#30-índice-de-regras)
31. [Índice de arquivos](#31-índice-de-arquivos)
32. [Matriz de validação de cobertura](#32-matriz-de-validação-de-cobertura)

---

## 1. Visão geral do sistema

### 1.1 Propósito

MultiScala é um aplicativo de gestão de escalas de trabalho para pequenas e médias empresas, executado inteiramente em Windows como um único executável portátil. Não requer instalação, servidor externo, banco de dados externo ou conexão com internet durante o uso normal.

### 1.2 Modelo arquitetural

```
┌──────────────────────────────────────────────────┐
│  MultiScala.Desktop (WinForms, .NET 10)           │
│  ┌─────────────────┐  ┌────────────────────────┐  │
│  │  MainForm.cs    │  │  AdministrationTabs.cs │  │
│  │  (UI principal) │  │  (abas de config)      │  │
│  └────────┬────────┘  └────────────────────────┘  │
│           │ HTTP via AdminApiClient                 │
│           ▼                                        │
│  ┌────────────────────────────────────────────┐   │
│  │  MultiScala.Api (ASP.NET Core 10, embedded)│   │
│  │  Program.cs — rotas mínimas                │   │
│  │  AppStore.cs — toda lógica de negócio      │   │
│  │  SQLite (WAL, schema v17)                  │   │
│  └────────────────────────────────────────────┘   │
│           │ HTTP público (opcional)                 │
│           ▼                                        │
│  ┌─────────────────────────────────────────┐      │
│  │  Navegador (consulta pública /public)   │      │
│  └─────────────────────────────────────────┘      │
└──────────────────────────────────────────────────┘
```

### 1.3 Tecnologias principais

| Componente | Tecnologia |
|---|---|
| Runtime | .NET 10, Windows x64 |
| UI | WinForms (System.Windows.Forms) |
| API | ASP.NET Core 10 Minimal API |
| Banco de dados | SQLite 3 (via Microsoft.Data.Sqlite + e_sqlite3.dll nativo) |
| PDF | SchedulePdfExportService (infraestrutura própria) |
| QR Code | QrCodeService (infraestrutura própria) |
| Atualização | GitHubUpdateClient + TransactionalUpdateInstaller |
| Criptografia de atualização | ECDSA/SHA-256 |

### 1.4 Versão atual

- **Versão:** 0.3.0-rc2 (2026-12-15) — build de avaliação, não lançamento estável
- **Schema SQLite:** v17 (`DatabaseSchemaVersion.Current = 17`)
- **Estratégia de release:** ZIP portátil para Windows x64 (`multiscala-0.3.0-win-x64.zip`)

---

## 2. Inventário completo de arquivos

### 2.1 Projetos .NET

```
src/
├── MultiScala.Api/              — API embarcada (ASP.NET Core)
├── MultiScala.Desktop/          — App WinForms
├── MultiScala.Infrastructure/   — Serviços de suporte
└── MultiScala.UpdateHelper/     — Utilitário de atualização transacional
```

### 2.2 MultiScala.Api (backend)

| Arquivo | Responsabilidade |
|---|---|
| `AppStore.cs` | Motor de negócio completo: schema, migrações, geração, validação, publicação, todas as operações CRUD (~3400+ linhas) |
| `Program.cs` | Configuração ASP.NET Core, todos os endpoints HTTP (~921 linhas) |
| `Models.cs` | Todos os DTOs de API (66 linhas) |
| `RetroactiveRestCycle.cs` | Lógica do ciclo de folga retroativa (60 linhas) |
| `Security.cs` | Autenticação, sessões, throttle de login |
| `AppConfiguration.cs` | Configuração de servidor/rede |
| `NationalHolidayCatalog.cs` | Importação de feriados nacionais |
| `ServerListenerOptions.cs` | Opções de listener (admin/público) |
| `SystemFileInventory.cs` | Inventário do sistema de arquivos |
| `WebRootLocator.cs` | Localização do webroot |
| `wwwroot/app.js` | Frontend administrativo (SPA em vanilla JS) |
| `wwwroot/app.css` | Estilos do frontend administrativo |
| `wwwroot/public/public.js` | Página pública de consulta |
| `wwwroot/public/public.css` | Estilos da página pública |
| `wwwroot/public/public-enhancements.css` | Estilos adicionais da página pública |

### 2.3 MultiScala.Desktop (interface)

| Arquivo | Responsabilidade |
|---|---|
| `MainForm.cs` | Janela principal: startup, shell, header, grade de escalas |
| `AdministrationTabs.cs` | Todas as abas de administração (parcial de MainForm) |
| `MainForm.ValidationMarkers.cs` | Marcação visual de conflitos na grade |
| `MainForm.HeaderQr.cs` | QR code e status de servidor no cabeçalho |
| `AdminApiClient.cs` | Cliente HTTP para o servidor local (~250 métodos) |
| `AppModels.cs` | DTOs da camada desktop (espelham Models.cs da API) |
| `ValidationCatalogTab.cs` | Aba de catálogo de validações |
| `ValidationCodeCatalog.cs` | Catálogo de códigos E001–E023, A001–A005 |
| `NetworkManagement.cs` | Gestão de rede e firewall |
| `NetworkPreferences.cs` | Preferências de rede persistidas |
| `ServerHost.cs` | Gerenciamento do ciclo de vida do servidor embarcado |
| `HelpForm.cs` | Janela de ajuda integrada (11 tópicos) |
| `TimeInputColumn.cs` | Coluna de DataGridView para entrada de horário |
| `Program.cs` | Entry point WinForms |

### 2.4 MultiScala.Infrastructure

| Arquivo | Responsabilidade |
|---|---|
| `SchedulePdfExportService.cs` | Geração de PDF (matriz e calendário) |
| `DatabaseBackupService.cs` | Backup/restore SQLite com challenge-response |
| `GitHubUpdateClient.cs` | Verificação de atualizações no GitHub Releases |
| `TransactionalUpdateInstaller.cs` | Instalação transacional com rollback |
| `UpdateManifest.cs` | Manifesto de atualização assinado |
| `UpdateTrustAnchor.cs` | Chave pública ECDSA para verificação de assinatura |
| `UpdateHelperLauncher.cs` | Lançador do helper de atualização |
| `UpdateHistoryStore.cs` | Histórico local de tentativas de atualização |
| `WindowsFirewallManager.cs` | Gerenciamento de regra de firewall Windows |
| `QrCodeService.cs` | Geração de QR codes |
| `PdfPngImage.cs` | Utilitário de imagens para PDF |
| `DatabaseSchemaVersion.cs` | Constante `Current = 17` |

### 2.5 MultiScala.UpdateHelper

| Arquivo | Responsabilidade |
|---|---|
| `Program.cs` | Utilitário de atualização transacional (processo separado) |

### 2.6 Documentação e configuração

| Arquivo | Conteúdo |
|---|---|
| `AGENTS.md` | Guia para agentes contribuidores |
| `CHANGELOG.md` | Histórico de mudanças (SemVer) |
| `README.md` | Documentação do projeto |
| `LICENSE` | MIT |
| `Directory.Build.props` | Versão central (`MultiScalaVersion`) |
| `documentos/MultiScala.md` | Especificação original do sistema |
| `documentos/AprimoramentoMotorEscalas.md` | Requisitos complementares do motor |
| `documentos/Complemento Operacional e Visual.md` | Requisitos visuais e operacionais |

---

## 3. Arquitetura geral

### 3.1 Fluxo de inicialização

```mermaid
sequenceDiagram
    participant W as WinForms (MainForm)
    participant S as ServerHost
    participant A as ASP.NET Core (AppStore)
    participant DB as SQLite

    W->>W: StartAsync()
    W->>W: Carrega NetworkPreferences.AutoStart
    W->>S: StartAsync() — inicia servidor embarcado
    S->>A: Inicializa AppStore
    A->>DB: Abre banco, executa migrações v1→v17
    A->>A: Carrega BuiltInAbsenceCategories
    S-->>W: Servidor pronto (porta admin + porta pública)
    W->>A: GET /api/status
    alt Não configurado
        W->>W: ShowSetupPanel()
    else Configurado
        W->>W: ShowLoginPanel()
        W->>A: POST /api/auth/login
        W->>W: LoadMainInterface()
    end
```

### 3.2 Duplo listener

O servidor ASP.NET Core escuta em dois endereços simultaneamente:

| Surface | Escopo | Autenticação | Dados expostos |
|---|---|---|---|
| **Admin** | `127.0.0.1:{port}` (loopback) | Sessão cookie obrigatória | Todos os dados |
| **Público** | `0.0.0.0:{port}` (rede) | Nenhuma | Apenas escalas publicadas (mínima PII) |

O middleware `ListenerSurfacePolicy` verifica a surface de cada request e aplica a política correta.

### 3.3 Serialização de requisições ao banco

Todas as operações de banco são serializadas por um `SemaphoreSlim databaseRequestGate` em `Program.cs`. Isso garante que somente uma operação de banco ocorra por vez, evitando conflitos em SQLite modo WAL.

### 3.4 Separação de responsabilidades

```
Program.cs          → Roteamento, autenticação, serialização de requisições
AppStore.cs         → Toda lógica de negócio, SQL direto, schema, migrações
RetroactiveRestCycle.cs → Cálculo puro do ciclo de folga retroativa
Security.cs         → LoginThrottle, hash de senha, sessões
```

### 3.5 Dependências NuGet principais

| Pacote | Uso |
|---|---|
| `Microsoft.Data.Sqlite` | Acesso SQLite |
| `SQLitePCLRaw.bundle_e_sqlite3` | Biblioteca nativa `e_sqlite3.dll` |
| `System.IdentityModel.Tokens.Jwt` (ou similar) | Sessões |
| `QRCoder` | Geração de QR code |
| Biblioteca de PDF interna | `SchedulePdfExportService` |

---

## 4. Esquema de banco de dados

### 4.1 Versão e migração

- **Versão atual:** `PRAGMA user_version = 17`
- **Constante:** `DatabaseSchemaVersion.Current = 17`
- **Migrações:** `ApplyMigrations()` em `AppStore.cs` (linhas ~320–413), com funções individuais `ExecuteSchema8()` ... `ExecuteSchema17()`
- **Modo:** WAL (`PRAGMA journal_mode=WAL`)
- **Localização padrão:** `%APPDATA%\MultiScala\multiscala.db` (nunca no diretório do executável)

### 4.2 Tabelas principais

#### `users`
```sql
CREATE TABLE users (
    id TEXT PRIMARY KEY,
    username TEXT NOT NULL UNIQUE,
    password_hash TEXT NOT NULL,
    role TEXT NOT NULL,  -- 'master' | 'admin'
    active INTEGER NOT NULL DEFAULT 1,
    created_at TEXT NOT NULL
)
```

#### `company`
```sql
CREATE TABLE company (
    id INTEGER PRIMARY KEY CHECK(id = 1),
    company_name TEXT NOT NULL,
    logo_url TEXT
)
```

#### `departments`
```sql
CREATE TABLE departments (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    active INTEGER NOT NULL DEFAULT 1,
    contract_weekly_minutes INTEGER
)
```

#### `employees`
```sql
CREATE TABLE employees (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    department_id TEXT REFERENCES departments(id),
    weekly_minutes INTEGER NOT NULL DEFAULT 2520,
    active INTEGER NOT NULL DEFAULT 1,
    group_id TEXT REFERENCES work_groups(id),
    subgroup_id TEXT REFERENCES work_subgroups(id),
    contract_weekly_minutes INTEGER,
    employment_start_date TEXT,
    employment_end_date TEXT
)
```

#### `work_groups`
```sql
CREATE TABLE work_groups (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    department_id TEXT NOT NULL REFERENCES departments(id),
    min_staff INTEGER,
    max_staff INTEGER,
    monthly_invert INTEGER NOT NULL DEFAULT 0,
    shift_id TEXT,
    alternate_shift_id TEXT,
    contract_weekly_minutes INTEGER,
    sync_schedules INTEGER NOT NULL DEFAULT 0  -- v16: "manter sempre juntos"
)
```

#### `work_subgroups`
```sql
CREATE TABLE work_subgroups (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    group_id TEXT NOT NULL REFERENCES work_groups(id),
    min_staff INTEGER,
    max_staff INTEGER,
    sync_sunday INTEGER NOT NULL DEFAULT 0  -- compartilham status de domingo
)
```

#### `schedules`
```sql
CREATE TABLE schedules (
    id TEXT PRIMARY KEY,
    year INTEGER NOT NULL,
    month INTEGER NOT NULL,
    department_id TEXT REFERENCES departments(id),
    status TEXT NOT NULL DEFAULT 'draft',  -- 'draft' | 'published'
    created_at TEXT NOT NULL,
    source_schedule_id TEXT REFERENCES schedules(id)
)
```

#### `schedule_entries`
```sql
CREATE TABLE schedule_entries (
    id TEXT PRIMARY KEY,
    schedule_id TEXT NOT NULL REFERENCES schedules(id),
    employee_id TEXT NOT NULL REFERENCES employees(id),
    date TEXT NOT NULL,
    status TEXT NOT NULL,  -- 'work' | 'off' | categoria de ausência
    start_time TEXT,
    break_start_time TEXT,
    break_end_time TEXT,
    end_time TEXT,
    break_minutes INTEGER,
    scheduled_minutes INTEGER,
    is_locked INTEGER NOT NULL DEFAULT 0,
    shift_id TEXT NOT NULL DEFAULT 'default',
    is_manual_anchor INTEGER NOT NULL DEFAULT 0,  -- v10: âncora de edição manual
    occurrence_abbreviation TEXT,  -- v14: abreviação da categoria
    occurrence_color TEXT          -- v14: cor da categoria
)
```

#### `scheduling_config`
```sql
CREATE TABLE scheduling_config (
    id INTEGER PRIMARY KEY CHECK(id = 1),
    weekly_minutes INTEGER NOT NULL DEFAULT 2520,
    days_off_per_week INTEGER NOT NULL DEFAULT 2,
    target_work_minutes_per_shift INTEGER NOT NULL DEFAULT 504,
    sunday_staffing INTEGER,
    max_consecutive_work_days INTEGER,
    strict_sunday_rotation INTEGER NOT NULL DEFAULT 0
)
```

#### `shift_rules`
```sql
CREATE TABLE shift_rules (
    id TEXT PRIMARY KEY,
    shift_id TEXT NOT NULL DEFAULT 'default',
    day_of_week INTEGER NOT NULL,  -- 0=Dom, 6=Sáb
    start_time TEXT NOT NULL,
    end_time TEXT NOT NULL,
    break_minutes INTEGER NOT NULL,
    break_start_time TEXT,
    break_end_time TEXT,
    name TEXT
)
```

#### `shift_exceptions`
```sql
CREATE TABLE shift_exceptions (
    id TEXT PRIMARY KEY,
    shift_id TEXT NOT NULL DEFAULT 'default',
    date TEXT NOT NULL,
    start_time TEXT NOT NULL,
    end_time TEXT NOT NULL,
    break_minutes INTEGER NOT NULL,
    break_start_time TEXT,
    break_end_time TEXT,
    name TEXT
)
```

#### `daily_staffing`
```sql
CREATE TABLE daily_staffing (
    id TEXT PRIMARY KEY,
    date TEXT,              -- data específica (exclusivo com day_of_week)
    day_of_week INTEGER,    -- dia recorrente (0–6)
    required_workers INTEGER NOT NULL,
    maximum_workers INTEGER,
    department_id TEXT REFERENCES departments(id),
    group_id TEXT REFERENCES work_groups(id),
    subgroup_id TEXT REFERENCES work_subgroups(id),
    shift_id TEXT
)
```

#### `rest_day_rules`
```sql
CREATE TABLE rest_day_rules (
    id TEXT PRIMARY KEY,
    day_of_week INTEGER NOT NULL,
    maximum_off INTEGER NOT NULL,
    minimum_off INTEGER,
    department_id TEXT REFERENCES departments(id),
    group_id TEXT REFERENCES work_groups(id),
    subgroup_id TEXT REFERENCES work_subgroups(id),
    shift_id TEXT
)
```

#### `availability`
```sql
CREATE TABLE availability (
    id TEXT PRIMARY KEY,
    employee_id TEXT NOT NULL REFERENCES employees(id),
    start_date TEXT NOT NULL,
    end_date TEXT NOT NULL,
    kind TEXT NOT NULL,  -- 'vacation'|'leave'|'blocked'|'preferred_off'|'required_off'|'special_occurrence'
    blocks_work INTEGER NOT NULL,
    public_note TEXT,
    category_id TEXT REFERENCES absence_categories(id),
    private_admin_note TEXT
)
```

#### `absence_categories`
```sql
CREATE TABLE absence_categories (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    abbreviation TEXT NOT NULL,
    description TEXT NOT NULL,
    color TEXT NOT NULL,
    is_active INTEGER NOT NULL DEFAULT 1,
    blocks_work INTEGER NOT NULL DEFAULT 1,
    counts_as_ordinary_day_off INTEGER NOT NULL DEFAULT 0,
    included_in_scheduled_hours INTEGER NOT NULL DEFAULT 0,
    affects_rotation INTEGER NOT NULL DEFAULT 1,
    publicly_visible INTEGER NOT NULL DEFAULT 0,
    public_note TEXT,
    private_admin_note TEXT
)
```

#### `holidays`
```sql
CREATE TABLE holidays (
    id TEXT PRIMARY KEY,
    date TEXT NOT NULL,
    name TEXT NOT NULL,
    kind TEXT NOT NULL,  -- 'national'|'state'|'municipal'|'optional'|'custom'
    work_allowed INTEGER NOT NULL DEFAULT 1,
    department_id TEXT REFERENCES departments(id),
    is_active INTEGER NOT NULL DEFAULT 1,
    required_workers INTEGER,
    maximum_workers INTEGER,
    special_start_time TEXT,
    special_end_time TEXT,
    special_break_minutes INTEGER
)
```

#### `schedule_holiday_snapshots`
```sql
CREATE TABLE schedule_holiday_snapshots (
    id TEXT PRIMARY KEY,
    schedule_id TEXT NOT NULL REFERENCES schedules(id),
    date TEXT NOT NULL,
    name TEXT NOT NULL,
    kind TEXT NOT NULL,
    work_allowed INTEGER NOT NULL,
    department_id TEXT,
    required_workers INTEGER,
    maximum_workers INTEGER,
    special_start_time TEXT,
    special_end_time TEXT,
    special_break_minutes INTEGER
)
```
> **Propósito:** Congela a política de feriados no momento da geração. A validação e publicação usam o snapshot se ele existir; garante imutabilidade histórica.

#### `employee_constraints`
```sql
CREATE TABLE employee_constraints (
    id TEXT PRIMARY KEY,
    employee_id TEXT NOT NULL REFERENCES employees(id),
    related_employee_id TEXT NOT NULL REFERENCES employees(id),
    kind TEXT NOT NULL  -- 'must_work_together' | 'must_not_share_off'
)
```

#### `retroactive_rest`
```sql
CREATE TABLE retroactive_rest (
    employee_id TEXT PRIMARY KEY REFERENCES employees(id),
    enabled INTEGER NOT NULL DEFAULT 0,
    reference_day INTEGER NOT NULL,     -- 1=Segunda, 6=Sábado
    reference_week_start TEXT NOT NULL, -- domingo AAAA-MM-DD
    effective_from TEXT,
    effective_through TEXT,
    updated_at TEXT NOT NULL
)
```

#### `employee_hours_exceptions`
```sql
CREATE TABLE employee_hours_exceptions (
    employee_id TEXT NOT NULL REFERENCES employees(id),
    date TEXT NOT NULL,
    weekly_minutes INTEGER NOT NULL,
    PRIMARY KEY (employee_id, date)
)
```

#### `audit_events`
```sql
CREATE TABLE audit_events (
    id TEXT PRIMARY KEY,
    user_id TEXT,
    username TEXT,
    event_type TEXT NOT NULL,
    entity_id TEXT,
    created_at TEXT NOT NULL,
    details TEXT NOT NULL
)
```

#### `network_config` (AppConfiguration)
```sql
CREATE TABLE network_config (
    id INTEGER PRIMARY KEY CHECK(id = 1),
    dual_listener_enabled INTEGER NOT NULL DEFAULT 0,
    public_port INTEGER NOT NULL DEFAULT 8765,
    public_bind_address TEXT
)
```

### 4.3 Histórico de migrações

| Versão | Principais mudanças |
|---|---|
| v1–v7 | Schema base: users, company, departments, employees, schedules, entries, config, groups, subgroups, availability, holidays, constraints |
| v8 | `shift_id` em `schedule_entries`, `absence_categories`, `shift_rules`, `shift_exceptions` |
| v9 | `retroactive_rest` |
| v10 | `is_manual_anchor` em `schedule_entries` |
| v11 | `work_groups.sync_schedules` não (v16) — ver abaixo |
| v12-v13 | Campos de feriados por setor, `schedule_holiday_snapshots` |
| v14 | `occurrence_abbreviation`, `occurrence_color` em `schedule_entries` |
| v15 | Atualização de cores das 29 categorias de ausência predefinidas |
| v16 | `work_groups.sync_schedules` (manter sempre juntos) |
| v17 | (Versão atual — detalhes em `ExecuteSchema17()`) |

---

## 5. Endpoints HTTP

### 5.1 Visão geral

Todos os endpoints são definidos em `src/MultiScala.Api/Program.cs`. Endpoints administrativos exigem cookie de sessão `multiscala_session` (HttpOnly, SameSite=Strict, 12h MaxAge). Endpoints públicos não exigem autenticação.

### 5.2 Endpoints de setup e status

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `GET` | `/api/status` | Nenhuma | Status: `{configured, version, publicUrl, publicPort}` |
| `POST` | `/api/setup` | Nenhuma | Configuração inicial: cria conta Master, banco de dados |
| `POST` | `/api/setup/database/inspect` | Nenhuma | Inspeciona banco existente sem escrita |
| `POST` | `/api/setup/database/select` | Nenhuma | Seleciona banco existente na configuração |
| `POST` | `/api/master/database/select` | Master | Troca banco em produção (com auditoria, invalidação de sessões) |

### 5.3 Endpoints de autenticação

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `POST` | `/api/auth/login` | Nenhuma | Login com username/password, retorna cookie |
| `POST` | `/api/auth/logout` | Sessão | Invalida sessão |
| `GET` | `/api/auth/me` | Sessão | Retorna usuário atual (401 se não autenticado) |

### 5.4 Endpoints administrativos

#### Empresa e usuários
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/company` | Dados da empresa |
| `PUT` | `/api/company` | Atualiza nome/logo |
| `GET` | `/api/admin/accounts` | Lista contas administrativas |
| `POST` | `/api/admin/accounts` | Cria conta administrativa |
| `PUT` | `/api/admin/accounts/{id}/status` | Ativa/desativa conta |
| `PUT` | `/api/admin/accounts/{id}/password` | Troca senha |
| `GET` | `/api/admin/database/schema-version` | Versão do schema |
| `GET` | `/api/admin/network` | Info de rede |
| `GET` | `/api/admin/file-inventory` | Inventário de arquivos do sistema |

#### Setores
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/departments` | Lista setores |
| `POST` | `/api/departments` | Cria setor |
| `PUT` | `/api/departments/{id}` | Atualiza setor |
| `DELETE` | `/api/departments/{id}` | Desativa setor |

#### Colaboradores
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/employees` | Lista colaboradores (filtro por `departmentId`) |
| `POST` | `/api/employees` | Cria colaborador |
| `PUT` | `/api/employees/{id}` | Atualiza colaborador |
| `DELETE` | `/api/employees/{id}` | Desativa colaborador |
| `GET` | `/api/employees/{id}/hours-exceptions` | Exceções de horas |
| `PUT` | `/api/employees/{id}/hours-exceptions/{date}` | Salva exceção de horas |
| `DELETE` | `/api/employees/{id}/hours-exceptions/{date}` | Remove exceção |

#### Grupos e subgrupos
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/groups` | Lista grupos (filtro por `departmentId`) |
| `POST` | `/api/groups` | Cria grupo |
| `PUT` | `/api/groups/{id}` | Atualiza grupo |
| `DELETE` | `/api/groups/{id}` | Remove grupo |
| `GET` | `/api/groups/{id}/subgroups` | Lista subgrupos do grupo |
| `POST` | `/api/groups/{id}/subgroups` | Cria subgrupo |
| `PUT` | `/api/subgroups/{id}` | Atualiza subgrupo |
| `DELETE` | `/api/subgroups/{id}` | Remove subgrupo |

#### Disponibilidade (ausências)
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/availability` | Lista ausências (filtro por `employeeId`) |
| `POST` | `/api/availability` | Registra ausência |
| `PUT` | `/api/availability/{id}` | Atualiza ausência |
| `DELETE` | `/api/availability/{id}` | Remove ausência |

#### Categorias de ausência
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/absence-categories` | Lista categorias |
| `POST` | `/api/absence-categories` | Cria categoria |
| `PUT` | `/api/absence-categories/{id}` | Atualiza categoria |
| `DELETE` | `/api/absence-categories/{id}` | Desativa categoria |

#### Feriados
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/holidays` | Lista feriados |
| `POST` | `/api/holidays` | Cria feriado |
| `PUT` | `/api/holidays/{id}` | Atualiza feriado |
| `DELETE` | `/api/holidays/{id}` | Remove/desativa feriado |
| `POST` | `/api/holidays/catalog/import` | Importa catálogo nacional por ano |

#### Configuração de escala
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/scheduling/config` | Retorna configuração completa |
| `PUT` | `/api/scheduling/config` | Salva configuração completa |

#### Restrições entre colaboradores
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/employee-constraints` | Lista restrições |
| `POST` | `/api/employee-constraints` | Cria restrição |
| `DELETE` | `/api/employee-constraints/{id}` | Remove restrição |

#### Folga retroativa
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/retroactive-rest` | Lista configurações |
| `PUT` | `/api/retroactive-rest/{employeeId}` | Salva/atualiza configuração |
| `DELETE` | `/api/retroactive-rest/{employeeId}` | Remove configuração |

#### Auditoria
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/audit` | Lista eventos de auditoria |

#### Backups
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/backups` | Lista backups disponíveis |
| `POST` | `/api/backups` | Cria backup manual |
| `GET` | `/api/backups/{id}/verify` | Verifica integridade do backup |
| `POST` | `/api/backups/{id}/restore/challenge` | Solicita desafio para restauração |
| `POST` | `/api/backups/{id}/restore` | Executa restauração com resposta ao desafio |

#### Escalas
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/schedules` | Lista escalas (filtro por ano/mês/setor/status) |
| `POST` | `/api/schedules/generate` | Gera nova escala (rascunho) |
| `GET` | `/api/schedules/{id}` | Retorna escala com entradas |
| `DELETE` | `/api/schedules/{id}` | Remove rascunho |
| `POST` | `/api/schedules/{id}/proposals` | Gera proposta de resolução de conflitos |
| `POST` | `/api/schedules/{id}/publish` | Valida e publica escala |
| `GET` | `/api/schedules/{id}/holidays` | Retorna snapshot de feriados da escala |
| `GET` | `/api/schedules/{id}/validate` | Valida sem publicar |
| `PATCH` | `/api/schedules/{id}/entries/{entryId}` | Edição manual de célula |
| `PUT` | `/api/schedules/{id}/entries/{entryId}/lock` | Bloqueia/desbloqueia célula |

#### PDF e atualizações
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/schedules/{id}/pdf` | Exporta PDF da escala |
| `GET` | `/api/updates/check` | Verifica atualização disponível |
| `POST` | `/api/updates/apply` | Aplica atualização |

### 5.5 Endpoints públicos

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `GET` | `/public` | Nenhuma | Página HTML de consulta pública |
| `GET` | `/api/public/schedules` | Nenhuma | Lista escalas publicadas (mínima PII) |
| `GET` | `/api/public/schedules/{id}` | Nenhuma | Retorna escala publicada com entradas |
| `GET` | `/api/public/company` | Nenhuma | Nome da empresa |

---

## 6. Motor de geração de escalas

### 6.1 Ponto de entrada: `GenerateSchedule()`

Localização: `AppStore.cs`, linhas ~1869–2723.

Parâmetros de entrada: `year`, `month`, `departmentId?`, `patternOffset`, `sourceScheduleId?`.

### 6.2 Fluxo completo de geração

```mermaid
flowchart TD
    A[GenerateSchedule chamado] --> B[Carrega: colaboradores, config, restrições]
    B --> C[Carrega: células bloqueadas do sourceSchedule]
    C --> D[Constrói Union-Find: must_work_together + sync_schedules]
    D --> E[Carrega grupos sync_schedules e sync_sunday]
    E --> F[Carrega contagens de domingo de escalas PUBLICADAS]
    F --> G[Monta candidateOptions por componente]
    G --> H{StrictSundayRotation?}
    H -->|Sim| I[Pré-filtra opções por candidato com menos domingos]
    H -->|Não| J[Usa todas as opções]
    I --> K[Loop de backtracking por semana]
    J --> K
    K --> L{Semana resolvida?}
    L -->|Sim| M[Registra escolha da semana]
    L -->|Não| N[Best-effort: usa melhor combinação parcial]
    M --> O[Reconciliação sync_sunday]
    N --> O
    O --> P[Loop pós-solver: satisfaz demandas restantes]
    P --> Q[Feriados sem expediente → força off]
    Q --> R[Persiste entradas com dados de ocorrência]
    R --> S[Retorna ID da escala gerada]
```

### 6.3 Estrutura Union-Find para restrições

Colaboradores com `must_work_together` são agrupados em componentes via Union-Find. Todos os membros de um componente compartilham os mesmos dias de folga.

Adicionalmente, grupos com `sync_schedules = true` automaticamente colocam todos os seus membros no mesmo componente, sem necessidade de configurar restrições individuais.

### 6.4 Algoritmo de backtracking

```
Para cada semana do mês:
  Para cada componente Union-Find:
    Gera todas as combinações de 2 dias de folga válidas
    (semana de 7 dias, escolha 2 não-consecutivos quando possível)
    
  Backtracking com max 250.000 nós:
    Para cada componente na semana:
      Para cada opção de folga candidata:
        Verifica restrições:
          - must_not_share_off (outros colaboradores)
          - RestDayRules (máx/mín por dia da semana)
          - DemandsFor (dimensionamento diário)
          - retroactive_rest (dia determinístico do ciclo)
        Se válida: adota e avança para próximo componente
        Se inválida: backtrack
    
    Se 250.000 nós esgotados: usa melhor esforço
```

### 6.5 `DemandsFor()` — cálculo de demanda diária

```
DemandsFor(date, department?, group?, subgroup?, shift?):
  1. Se feriado sem expediente (nonWorkingHoliday): retorna {} (vazio)
  2. Se feriado com demanda específica: retorna {requiredWorkers, maximumWorkers}
  3. Caso contrário:
     - Soma regras de DailyStaffing por data específica
     - Soma regras de DailyStaffing por day_of_week
     - Adiciona SundayStaffing se domingo e sundayStaffing configurado
     - Adiciona limites de grupo/subgrupo (min/max)
  4. Retorna demanda efetiva
```

### 6.6 `ResolveShift()` — resolução de turno

```
ResolveShift(config, date, shiftId):
  1. Verifica shift_exceptions onde date = date e shift_id = shiftId
  2. Se encontrado: retorna horário da exceção
  3. Senão: busca shift_rules onde day_of_week = date.DayOfWeek e shift_id = shiftId
  4. Retorna null se nenhum encontrado
```

### 6.7 `EffectiveGroupShiftId()` — inversão mensal de turno

Grupos com `monthly_invert = true` e `alternate_shift_id` definido alternam entre `shift_id` e `alternate_shift_id` a cada mês. Meses pares usam o turno base; meses ímpares usam o alternado (ou vice-versa, conforme paridade do mês).

### 6.8 Reconciliação sync_sunday

Após o backtracking, colaboradores do mesmo subgrupo com `sync_sunday = true` são sincronizados: se qualquer membro do subgrupo trabalhou no domingo, todos os outros membros que tiveram folga no domingo são ajustados para trabalho (preservando o restante das folgas semanais).

### 6.9 Loop pós-solver

Após o backtracking, o solver verifica cada data do mês novamente para satisfazer demandas insatisfeitas (principalmente para colaboradores não cobertos pelo backtracking de semanas completas, como colaboradores com datas de início/fim de vínculo).

### 6.10 Geração por melhor esforço

Três pontos que antes abortavam a geração agora continuam com melhor esforço:
1. Solver semanal sem solução em 250.000 nós
2. Impossibilidade de satisfazer dimensionamento mínimo no loop pós-solver
3. Validação de regras incompatíveis após inserção

O resultado é um rascunho com violações visíveis ao administrador; publicação permanece protegida pela validação completa.

---

## 7. Inventário de regras

### 7.1 Regras de geração (aplicadas pelo solver)

| ID | Regra | Fonte | Comportamento de falha |
|---|---|---|---|
| R01 | 5×2: exatamente 2 folgas por semana | Config `days_off_per_week` | Best-effort + violação |
| R02 | Colaborador indisponível → `off` obrigatório | `availability.blocks_work = 1` | Forçado (não backtrack) |
| R03 | `required_off` → off obrigatório | `availability.kind = required_off` | Forçado |
| R04 | `counts_as_ordinary_day_off` → conta como folga semanal | `absence_categories` | Contabilizado no 5×2 |
| R05 | Dimensionamento mínimo por data/dia | `daily_staffing.required_workers` | Best-effort |
| R06 | Dimensionamento máximo por data/dia | `daily_staffing.maximum_workers` | Backtrack |
| R07 | Limite máximo de folgas por dia da semana | `rest_day_rules.maximum_off` | Backtrack |
| R08 | Limite mínimo de folgas por dia da semana | `rest_day_rules.minimum_off` | Backtrack |
| R09 | Limite domingo (`sunday_staffing`) | `scheduling_config.sunday_staffing` | Warning pós-edição |
| R10 | `must_not_share_off` → folgas em dias diferentes | `employee_constraints` | Backtrack |
| R11 | `must_work_together` → mesmos dias de folga | `employee_constraints` | Union-Find |
| R12 | Feriado sem expediente → off para todos | `holidays.work_allowed = 0` | Forçado |
| R13 | Folga retroativa → dia determinístico | `retroactive_rest` | Best-effort + violação |
| R14 | Rodízio estrito de domingo | `strict_sunday_rotation` | Best-effort (warning) |
| R15 | sync_schedules → mesmo componente | `work_groups.sync_schedules` | Union-Find |
| R16 | sync_sunday → mesmo status de domingo | `work_subgroups.sync_sunday` | Reconciliação pós-solver |
| R17 | Células bloqueadas preservadas | `is_locked = 1` | Preservadas sem backtrack |
| R18 | Âncoras manuais preservadas | `is_manual_anchor = 1` | Preservadas no replanejamento |
| R19 | Colaborador inativo → não escalado | `employees.active = 0` | Excluído da geração |
| R20 | Vigência de vínculo | `employment_start/end_date` | Excluído fora do período |

### 7.2 Regras de validação (aplicadas pelo validador)

Localização: `AppStore.cs`, `ValidateSchedule()`, linhas ~2843–3350.

| Código | Descrição | Severidade |
|---|---|---|
| E001 | Violação 5×2: semana com ≠2 folgas | error (bloqueia publicação) |
| E002 | Colaborador escalado em data de indisponibilidade bloqueante | error |
| E003 | Feriado fechado com colaborador escalado | error |
| E004 | Restrição `must_not_share_off` violada | error |
| E005 | Colaborador ausente do mês (sem entradas) | error |
| E006 | Duplicata de entrada para mesmo colaborador/data | error |
| E007 | Folga retroativa divergente (célula não bloqueada) | warning |
| E008 | Dimensionamento diário insuficiente | warning (após edição manual) |
| E009 | Dimensionamento diário em excesso | warning |
| E010 | Limite de folgas por dia da semana violado (máx) | error |
| E011 | Limite de folgas por dia da semana violado (mín) | error |
| E012 | Rodízio de domingo fora de ordem | warning |
| E013 | Dimensionamento de domingo insuficiente | warning |
| E014 | Dimensionamento de domingo em excesso | warning |
| E015 | Limite mínimo de grupo/subgrupo violado | warning |
| E016 | Limite máximo de grupo/subgrupo violado | warning |
| E017 | Máximo de dias consecutivos de trabalho excedido | warning |
| E018 | Descanso entre turnos insuficiente (interjornada) | warning |
| A001–A005 | Avisos informativos sobre métricas de horas | warning |

### 7.3 Categorias de ausência predefinidas (BuiltInAbsenceCategories)

29 categorias com IDs de `absence_01` a `absence_29`:

| Faixa | Tipo | Cor |
|---|---|---|
| Folga ordinária/compensatória/especial | Azul |
| Férias | Verde |
| Licenças (maternidade, paternidade, etc.) | Rosa/roxo |
| Afastamentos médicos (CID, acidente) | Vermelho |
| Obrigações cívicas (eleitoral, júri, militar) | Âmbar/esmeralda |
| Outros/legados | Cinza/aço |

---

## 8. Interface desktop (WinForms)

### 8.1 Janela principal (`MainForm.cs`)

- **Dimensões:** 1600×1000 padrão, mínimo 1280×820
- **Estrutura:** Header (Navy) + Content Panel + Footer

#### Campos principais
| Campo | Tipo | Uso |
|---|---|---|
| `_server` | `ServerHost` | Ciclo de vida do servidor embarcado |
| `_api` | `AdminApiClient?` | Cliente HTTP para o servidor |
| `_user` | `UserDto?` | Usuário autenticado atual |
| `_currentSchedule` | `ScheduleDto?` | Escala carregada na grade |
| `_schedules` | `IReadOnlyList<ScheduleSummaryDto>` | Lista de escalas para navegação |
| `_holidayDates` | `IReadOnlyDictionary<DateOnly, string>` | Marcadores de feriados na grade |
| `_validationErrors/_validationWarnings/_validationLog` | `RichTextBox` | Painéis de validação |

#### Header
- Logo, título do app, status de conexão
- Painel de endereço público com QR code
- Botões: `? Ajuda`, `Sair`

### 8.2 Grade de escalas

A grade principal é um `DataGridView` onde:
- Linhas = colaboradores
- Colunas = dias do mês
- Células mostram `work`/`off` ou abreviação de categoria
- Domingos têm destaque amarelo
- Linhas alternadas: `#F5F8FC` (par) / `#EDF1F8` (ímpar)
- Células com conflito marcadas em vermelho

### 8.3 Abas de administração (`AdministrationTabs.cs`)

| Aba | Funcionalidade |
|---|---|
| **Regras de escala** | Jornada, 5×2, rodízio de domingo, dias consecutivos; sub-abas: Demanda por data, Horários especiais, Folgas por dia, Folga retroativa |
| **Colaboradores** | CRUD de colaboradores, desativação, reativação |
| **Setores** | CRUD de setores |
| **Grupos** | CRUD de grupos com subgrupos, configuração de turno, inversão mensal, sync_schedules |
| **Disponibilidade** | Férias/ocorrências por colaborador; Categorias de ausência |
| **Feriados** | CRUD de feriados, importação de catálogo nacional |
| **Restrições** | Pares de colaboradores: must_work_together / must_not_share_off |
| **Validações** | Catálogo de códigos E001–E023, A001–A005 |
| **Backups** | Criar, verificar, restaurar com challenge-response |
| **Auditoria** | Log de eventos |
| **Rede** | Config de listener público, QR code, firewall |
| **Atualizações** | Verificar, aplicar atualização |
| **Inventário** | Inventário de arquivos do sistema |

### 8.4 Configuração da grade de horários por turno

A grade `_shiftsGrid` permite selecionar múltiplos dias da semana para o mesmo turno (dialog modal `CheckedListBox`). Ao salvar, cada dia é persistido como regra individual compatível com o schema.

### 8.5 Configuração de folga retroativa

A grade `_retroactiveRestGrid` tem:
- Coluna `employee` (somente leitura)
- Checkbox `enabled`
- ComboBox `referenceDay` (Segunda a Sábado)
- Text `referenceWeek` (domingo AAAA-MM-DD)
- Text `effectiveFrom` / `effectiveThrough`
- Botão **Replicar linha aos selecionados**: copia configuração de uma linha para várias

---

## 9. Frontend web administrativo

### 9.1 Arquitetura

O frontend administrativo (`wwwroot/app.js`) é uma Single Page Application em vanilla JavaScript, servida pelo ASP.NET Core no endereço admin (loopback). Não usa frameworks externos.

### 9.2 Funcionalidades

Espelha as abas do WinForms, com as mesmas operações CRUD via chamadas ao mesmo backend. A maioria dos casos de uso administrativos é feita primariamente pelo WinForms; o frontend web é uma interface alternativa para o mesmo backend.

### 9.3 Restrições

- Disponível apenas no endereço admin (loopback: `127.0.0.1`)
- Requer autenticação
- Nunca exposto na interface pública

---

## 10. Página pública

### 10.1 Localização

`wwwroot/public/public.js` + `public.css` + `public-enhancements.css`

Rota: `GET /public` (ou endereço configurado como público)

### 10.2 Dados expostos

- Nome da empresa
- Lista de escalas publicadas
- Entradas de escalas publicadas (status de trabalho/folga por colaborador/data)
- Feriados (do snapshot imutável da escala)
- Notas de ocorrências **explicitamente marcadas como públicas** (`publicly_visible = 1`)
- Abreviação e cor de categorias visíveis publicamente

### 10.3 Dados NUNCA expostos na página pública

- Dados pessoais de colaboradores além do nome
- Notas administrativas privadas (`private_admin_note`)
- Categorias de ausência não públicas
- Dados de rascunhos
- Credenciais, hashes, configurações internas

### 10.4 Características visuais

- Responsiva com margem de 10px
- Layout móvel sem rolagem horizontal global
- Matriz internamente rolável
- Coluna compacta do colaborador
- Símbolos circulares acessíveis para trabalho/folga
- Domingos com destaque amarelo
- Indicação visual segura de feriados

---

## 11. Sistema de grupos, subgrupos e turnos

### 11.1 Hierarquia

```
Setor (Department)
└── Grupo (WorkGroup)
    ├── Subgrupo (WorkSubgroup)
    │   └── Colaboradores
    └── Colaboradores (sem subgrupo)
```

### 11.2 Atributos de grupo

| Campo | Tipo | Descrição |
|---|---|---|
| `name` | string | Nome do grupo |
| `department_id` | FK | Setor ao qual pertence |
| `min_staff` | int? | Mínimo de trabalhando por dia |
| `max_staff` | int? | Máximo de trabalhando por dia |
| `monthly_invert` | bool | Alterna turno base/alternado por mês |
| `shift_id` | string? | ID do turno base |
| `alternate_shift_id` | string? | ID do turno alternado |
| `contract_weekly_minutes` | int? | Jornada contratual do grupo |
| `sync_schedules` | bool | Todos compartilham mesmos dias de folga |

### 11.3 Atributos de subgrupo

| Campo | Tipo | Descrição |
|---|---|---|
| `name` | string | Nome do subgrupo |
| `group_id` | FK | Grupo pai |
| `min_staff` | int? | Mínimo de trabalhando por dia |
| `max_staff` | int? | Máximo de trabalhando por dia |
| `sync_sunday` | bool | Membros compartilham status de domingo |

### 11.4 Turnos (ShiftRules)

Cada turno é identificado por um `shift_id` (string arbitrária, default = "default"). Regras de turno são por `(shift_id, day_of_week)`. Exceções são por `(shift_id, date)`.

Campos de um turno:
- `start_time`, `end_time`: horários de início/fim
- `break_start_time`, `break_end_time`: início/fim do intervalo
- `break_minutes`: duração do intervalo
- `name`: nome descritivo

### 11.5 Inversão mensal

`EffectiveGroupShiftId(config, group, month)`:
- Se `monthly_invert = false`: retorna `shift_id`
- Se `monthly_invert = true` e mês ímpar: retorna `alternate_shift_id`
- Se `monthly_invert = true` e mês par: retorna `shift_id`
- (ou vice-versa dependendo da paridade de referência)

---

## 12. Rodízio de domingo

### 12.1 Mecanismo básico

A contagem de domingos por colaborador é calculada exclusivamente a partir de **escalas publicadas** (status = 'published'). Rascunhos não avançam o ciclo.

A cada geração, o solver consulta quantos domingos cada colaborador trabalhou em publicações anteriores para o mesmo setor.

### 12.2 Rodízio estrito (`StrictSundayRotation`)

Quando `strict_sunday_rotation = true` na configuração:
1. O solver ordena colaboradores elegíveis por contagem crescente de domingos publicados
2. Atribui domingos de trabalho priorizando quem trabalhou menos
3. Respeita ausências e bloqueios
4. Validação verifica se a ordem foi respeitada

**Comportamento de falha:** Se o rodízio estrito for impossível de satisfazer (ex: ausências impedem a ordem ideal), o solver usa melhor esforço e emite `Console.Error.WriteLine("[warn] ...")` ao invés de abortar.

### 12.3 sync_sunday em subgrupos

Quando `sync_sunday = true` em um subgrupo: após o backtracking, se qualquer membro trabalhou no domingo, todos os outros são ajustados para trabalho também (redistribuindo as folgas semanais necessárias para outros dias).

### 12.4 Contagem e validação

- `SundaysWorked` é uma das métricas retornadas em `EmployeeScheduleMetricsDto`
- O validador verifica a ordem de rodízio e emite `E012` se violada
- `sunday_staffing_shortage` / `sunday_staffing_excess` são warnings (não bloqueiam publicação)

---

## 13. Folga retroativa

### 13.1 Conceito

A folga retroativa é um sistema de rodízio semanal determinístico onde um colaborador tem uma folga "fixa" que percorre a semana em sentido regressivo: Sábado → Sexta → Quinta → Quarta → Terça → Segunda, e então volta ao início.

Isso cria um ciclo de 6 semanas (os 6 dias úteis de segunda a sábado). O domingo tem rodízio próprio e **não entra neste ciclo**.

### 13.2 Implementação: `RetroactiveRestCycle.cs`

```csharp
// Ciclo determinístico: Sábado, Sexta, Quinta, Quarta, Terça, Segunda
static readonly DayOfWeek[] Cycle = { Saturday, Friday, Thursday, Wednesday, Tuesday, Monday };

// Para uma data e referência, calcula qual dia de folga deve ser dado
GetRequiredDay(date, referenceWeekStart, referenceDay):
  weekStart = GetWeekStart(date)
  weeksDiff = (weekStart - referenceWeekStart).Days / 7
  cycleIndex = Array.IndexOf(Cycle, (DayOfWeek)referenceDay)
  newIndex = PositiveModulo(cycleIndex + weeksDiff, 6)
  return Cycle[newIndex]

// Retorna a data concreta da folga obrigatória
GetRequiredDate(date, referenceWeekStart, referenceDay):
  requiredDay = GetRequiredDay(date, ...)
  weekStart = GetWeekStart(date)  // domingo da semana
  return weekStart.AddDays((int)requiredDay)

// IsEffective verifica se o ciclo se aplica à data (dentro de effective_from..through)
```

### 13.3 Configuração por colaborador

Cada colaborador pode ter uma configuração individual em `retroactive_rest`:
- `enabled`: ativa/inativa
- `reference_day`: dia inicial do ciclo (1=Segunda, 6=Sábado)
- `reference_week_start`: domingo que inicia a semana âncora
- `effective_from` / `effective_through`: vigência inclusiva (opcional)

**Exemplo:** Semana âncora 2027-01-03 (domingo) + sábado → primeira folga 2027-01-09; semana seguinte o ciclo recua para sexta (2027-01-15).

### 13.4 Integração com geração

No solver, quando um colaborador tem folga retroativa ativa:
1. Para cada semana, calcula o dia obrigatório via `GetRequiredDate()`
2. Prioriza combinações de folga que incluem esse dia
3. Células explicitamente bloqueadas (`is_locked = 1`) são exceções pontuais (preservadas sem verificar o ciclo)
4. Células manuais (`is_manual_anchor = 1`) são preservadas mas **validadas** (gerando warning E007 se divergirem)

### 13.5 Feriados e folga retroativa

- Feriado sem expediente coincidindo com a folga retroativa: conta como uma das duas folgas (seção 8.1 da spec)
- Feriado sem expediente não coincidindo: adicionado como descanso extra além das duas ordinários (seção 8.2)

---

## 14. Implementação do regime 5×2

### 14.1 Definição

O regime 5×2 exige que todo colaborador tenha exatamente **2 dias de folga por semana de 7 dias** (domingo a sábado).

Configuração: `scheduling_config.days_off_per_week = 2` (fixo na UI: "Regime semanal: 5×2 (duas folgas)").

### 14.2 Implementação no solver

O backtracking garante o 5×2 ao nível de semana: cada componente Union-Find recebe exatamente `days_off_per_week` combinações de dias de folga por semana.

Exceções que contam como folga ordinária (`absence_categories.counts_as_ordinary_day_off = 1`) são contabilizadas no 5×2.

Feriados sem expediente contam como folga (ver seção 13.5).

### 14.3 Validação 5×2

O validador verifica todas as semanas completas (domingo–sábado inteiramente dentro do período da escala). Semanas nas bordas do mês com dias fora do período são marcadas como `BoundaryWeeksNotFullyEvaluated`.

Violação 5×2 é código `E001`, severidade `error`, **bloqueia publicação**.

### 14.4 Painel 5×2 na interface

O painel mostra total de descansos em cada semana completa vs meta de 2 por colaborador (ex: "12" para 6 colaboradores). Isso permite ao administrador identificar visualmente semanas com déficit ou excesso.

---

## 15. Cobertura operacional (dimensionamento)

### 15.1 Regras de dimensionamento diário

Configuradas em `daily_staffing`:
- **Por data específica:** `date = '2027-01-15'`
- **Por dia da semana recorrente:** `day_of_week = 1` (segunda)
- Nunca ambos na mesma regra
- Escopo opcional: setor, grupo, subgrupo, turno
- `required_workers`: mínimo (ou exato se igual ao máximo)
- `maximum_workers`: máximo (opcional)

### 15.2 Dimensionamento de domingo

Configurado em `scheduling_config.sunday_staffing`: número máximo de colaboradores com folga no domingo. Quando violado por edição manual, gera warning (não bloqueia publicação).

### 15.3 Feriados com demanda especial

Feriados com `work_allowed = 1` podem ter:
- `required_workers`: mínimo de equipe
- `maximum_workers`: máximo de equipe
- Horário especial: `special_start/end_time`, `special_break_minutes`

### 15.4 Snapshots de feriados

No momento da geração, a política de feriados é congelada em `schedule_holiday_snapshots`. Validação e publicação usam o snapshot se ele existir, garantindo imutabilidade histórica. Isso significa que alterar um feriado após a geração de uma escala não afeta o comportamento daquela escala.

### 15.5 Regras de folga por dia da semana (`RestDayRules`)

| Campo | Descrição |
|---|---|
| `day_of_week` | Dia (0=Dom, 6=Sáb) |
| `maximum_off` | Máx de folgas (0 = proíbe folga no dia) |
| `minimum_off` | Mín de folgas (opcional) |
| `department_id` | Escopo por setor |
| `group_id` | Escopo por grupo |
| `subgroup_id` | Escopo por subgrupo |
| `shift_id` | Escopo por turno |

Violações são `E010` (máx) e `E011` (mín), severidade `error`, bloqueiam publicação.

---

## 16. Edição manual de escalas

### 16.1 Mecanismo

`UpdateScheduleEntry()` em `AppStore.cs` (linhas ~2786–2817):
- Altera `status` da entrada (work/off/categoria de ausência)
- Define `is_manual_anchor = 1` automaticamente
- Se o turno não tem horário configurado para o dia, usa `TargetWorkMinutesPerShift` como minutagem provisória

**Rota HTTP:** `PATCH /api/schedules/{id}/entries/{entryId}`
**DTO:** `ScheduleEntryUpdate(Status, ShiftId?)`

### 16.2 Comportamento de âncoras manuais

Quando uma proposta (`POST /api/schedules/{id}/proposals`) é gerada a partir de um rascunho:
- Células com `is_manual_anchor = 1` são tratadas como células bloqueadas
- O solver as preserva e minimiza mudanças no restante

### 16.3 Bloqueio explícito vs âncora manual

| Tipo | Campo | Preservado em geração | Exceção ao ciclo retroativo |
|---|---|---|---|
| Bloqueio explícito | `is_locked = 1` | Sim | Sim (exceção pontual) |
| Âncora manual | `is_manual_anchor = 1` | Sim (como locked) | Não (gera warning E007) |

**Rota de bloqueio:** `PUT /api/schedules/{id}/entries/{entryId}/lock`
**DTO:** `ScheduleEntryLockUpdate(IsLocked)`

### 16.4 Interface de edição

Duplo clique em célula na grade → alterna work/off (ou abre seletor de turno).
Botão "Bloquear" / "Desbloquear" na barra de ferramentas da escala.
Botão "Converter em bloqueio explícito" disponível quando célula é âncora manual.

---

## 17. Detecção de conflitos e apresentação

### 17.1 Validação sob demanda

`GET /api/schedules/{id}/validate` retorna `ScheduleValidationDto`:
```
{
    is_valid: bool,
    checked_complete_weeks: int,
    boundary_weeks_not_fully_evaluated: int,
    scope: string,
    issues: [{ code, severity, message, employee_id?, date? }],
    employee_metrics: [EmployeeScheduleMetricsDto]
}
```

### 17.2 Painel de validação na interface

Quatro áreas de resumo:
1. Contagem de erros (vermelho) — bloqueiam publicação
2. Contagem de avisos (amarelo) — não bloqueiam
3. Log detalhado por código
4. Métricas por colaborador

### 17.3 Catálogo de validações (`ValidationCodeCatalog.cs`)

Cada código tem:
- ID estável (E001–E023, A001–A005)
- Título em português
- Descrição da regra
- Causas comuns
- Impacto
- Sugestões de resolução

Codes não catalogados recebem identificador genérico sem expor nome técnico interno.

### 17.4 Marcação visual na grade

`MainForm.ValidationMarkers.cs`: células com conflito recebem fundo vermelho. Erros e avisos são diferenciados visualmente na grade.

### 17.5 Diálogo de conflito em geração

Quando a geração falha por turno não configurado, um diálogo mais informativo:
- Exibe mensagem original de diagnóstico
- Parágrafo explicativo
- Botão **Ir para Regras de escala** que navega diretamente para a aba

---

## 18. Motor de resolução de conflitos

### 18.1 Proposta de resolução

`POST /api/schedules/{id}/proposals` gera uma proposta independente a partir de um rascunho existente:
- Célular bloqueadas e âncoras manuais do rascunho são preservadas
- O solver tenta resolver os conflitos detectados
- A proposta é um novo rascunho (não altera o original)
- Parâmetro: `ScheduleProposalRequest(PatternOffset = 0)`

### 18.2 Fluxo do botão RESOLUÇÃO DE CONFLITOS

1. Valida primeiro as regras configuradas
2. Se não há conflito: informa explicitamente
3. Se há conflitos: cria rascunho independente
4. Exibe: problemas de origem, validação candidata, células alteradas
5. Abre o novo rascunho para revisão
6. Se regras incompatíveis: explica falha, não persiste proposta parcial

### 18.3 Limitações

- A resolução de conflitos é melhor esforço: se as regras são impossíveis de satisfazer simultaneamente, o solver não garante uma solução completa
- Decisão de aceitar ou rejeitar a proposta é sempre do administrador
- A proposta não é publicada automaticamente

---

## 19. Rascunhos vs escalas publicadas

### 19.1 Estados de escala

| Status | Descrição |
|---|---|
| `draft` | Rascunho — editável, pode ter violações |
| `published` | Publicada — imutável, passou validação completa |

### 19.2 Publicação (`PublishSchedule()`)

Localização: `AppStore.cs`, linhas ~2736–2778.

Fluxo:
1. Executa `ValidateSchedule()` completo
2. Se há erros de severidade `error`: rejeita publicação
3. Se válida ou apenas warnings: altera status para `published`
4. Erros que bloqueiam publicação:
   - Violação 5×2 (E001)
   - Colaborador em indisponibilidade bloqueante (E002)
   - Feriado fechado com colaborador escalado (E003)
   - Restrição must_not_share_off violada (E004)
   - Colaborador ausente do mês (E005)
   - Duplicata de entrada (E006)
   - Limite de folgas por dia violado (E010, E011)
5. Warnings que NÃO bloqueiam: dimensionamento (E008, E009), domingo (E013, E014), grupos (E015, E016), consecutivos (E017), interjornada (E018), folga retroativa (E007), rodízio de domingo (E012)

### 19.3 Impacto da publicação no rodízio

- Contagens de domingo para `StrictSundayRotation` são calculadas **somente de escalas publicadas**
- Rascunhos não avançam o ciclo
- Isso garante que apenas decisões finais afetam o planejamento futuro

### 19.4 Múltiplos rascunhos

O sistema permite múltiplos rascunhos simultâneos para o mesmo período. A geração de proposta cria um novo rascunho sem apagar o original. Apenas um pode ser publicado; a publicação de um não afeta outros rascunhos.

---

## 20. Exportação e documentos

### 20.1 Exportação PDF

**Rota:** `GET /api/schedules/{id}/pdf`
**Serviço:** `SchedulePdfExportService` em `MultiScala.Infrastructure`

Funcionalidades:
- Exporta em dois formatos: **matriz** (grade colaboradores×datas) e **calendário**
- Suporte a logo empresarial opcional
- Nomes longos em linhas seguras
- Horários completos fora das células compactas
- Formatação de feriados via snapshot imutável da escala

### 20.2 QR Code

**Serviço:** `QrCodeService` em `MultiScala.Infrastructure`

Uso:
- Exibido permanentemente no cabeçalho da janela principal
- Link para a consulta pública via rede local
- Verificação periódica de disponibilidade do listener público
- Clique para ampliar em modal
- Botão copiar/abrir URL

---

## 21. Usuários, permissões e segurança

### 21.1 Papéis

| Papel | Capacidades |
|---|---|
| `master` | Tudo: troca de banco, gestão de contas, backup/restore, toda administração |
| `admin` | Administração normal sem troca de banco ou gestão de contas |

### 21.2 Autenticação

- **Sessão:** Cookie `multiscala_session` (HttpOnly, SameSite=Strict, MaxAge 12h)
- **Throttle:** `LoginThrottle` — lockout de 10 minutos após falhas consecutivas
- **Senhas:** Apenas hashes armazenados (nunca plaintext)
- **Setup:** Primeira execução cria conta Master; outras contas criadas pelo Master

### 21.3 Segurança dos endpoints

- Endpoints admin: verificam cookie de sessão válido
- Endpoints públicos: sem autenticação, dados mínimos
- `ListenerSurfacePolicy`: middleware verifica surface (admin vs público) e bloqueia rotas cruzadas
- `databaseRequestGate`: serializa operações de banco (evita race conditions)

### 21.4 Backup/restore com challenge-response

1. Admin solicita challenge: `POST /api/backups/{id}/restore/challenge`
2. Recebe `{challenge, expiresAt}` — uso único
3. Envia resposta: `POST /api/backups/{id}/restore` com `{challenge}`
4. Servidor valida que o challenge não foi usado e não expirou
5. Executa backup preventivo antes de restaurar
6. Invalida todas as sessões ativas após restauração

### 21.5 Atualização com verificação criptográfica

- Manifesto de atualização assinado com ECDSA/SHA-256
- `UpdateTrustAnchor.cs` contém a chave pública embedded
- `GitHubUpdateClient.cs` verifica assinatura antes de aplicar
- `TransactionalUpdateInstaller.cs`: rollback automático se a instalação falhar

---

## 22. Servidor local e rede

### 22.1 Configuração padrão

| Parâmetro | Padrão |
|---|---|
| Admin listener | `127.0.0.1:{adminPort}` |
| Público listener | `0.0.0.0:{publicPort}` (desativado por padrão) |
| Porta pública padrão | 8765 |

### 22.2 Ativação do servidor público

Configurado via `network_config` no banco. Quando ativado:
1. O servidor escuta em `0.0.0.0:{publicPort}`
2. Regra de firewall Windows é criada/gerenciada pelo `WindowsFirewallManager`
3. Escopo da regra: TCP, executável específico, perfil Privado, sub-rede local
4. QR code e URL são exibidos no cabeçalho

### 22.3 Gestão do firewall

`WindowsFirewallManager.cs`:
- Cria regra `netsh advfirewall` limitada ao executável e TCP
- Escopo: perfil Privado e sub-rede local (não Internet)
- Remove regra quando servidor público é desativado

### 22.4 Gestão do ciclo de vida do servidor

`ServerHost.cs`:
- Inicia o servidor ASP.NET Core como processo embarcado
- Monitora saúde do servidor
- Permite restart em caso de falha
- Encerra limpo ao fechar o app

### 22.5 Verificação periódica

A interface verifica periodicamente o listener público e:
- Remove o endereço/QR quando o servidor fica indisponível
- Atualiza a URL quando a interface de rede muda

---

## 23. Versionamento e distribuição

### 23.1 Versionamento SemVer

- Versão centralizada em `Directory.Build.props` → propriedade `MultiScalaVersion`
- Todos os assemblies usam a mesma versão
- Endpoint `GET /api/status` retorna `version` do assembly
- Versão atual: `0.3.0-rc2` (avaliação, não estável)

### 23.2 Distribuição

- **Formato:** ZIP portátil (`multiscala-0.3.0-win-x64.zip`)
- **Target:** Windows x64, .NET 10 (self-contained)
- **Arquivos incluídos:** `MultiScala.Desktop.exe`, `e_sqlite3.dll` (biblioteca nativa SQLite), assets web
- **NÃO incluídos:** banco de dados, credenciais, dados reais

### 23.3 CI/CD

- GitHub Actions: build + testes
- Workflow separado e manual para preparar draft de release (não publicação automática)
- Release requer aprovação explícita do owner do projeto

### 23.4 Mecanismo de atualização

1. `GET /api/updates/check` → verifica manifesto no GitHub Releases
2. Verifica assinatura ECDSA/SHA-256
3. Verifica hashes de arquivos individuais
4. Verifica compatibilidade de versão
5. Faz staging seguro (não substitui arquivos em uso)
6. `TransactionalUpdateInstaller.cs` aplica com rollback automático
7. `UpdateHistoryStore.cs` mantém histórico local de tentativas (sem URLs ou caminhos absolutos)
8. Verificação de espaço em disco antes de baixar/descompactar

---

## 24. Testes e qualidade

### 24.1 Política de testes direcionados (AGENTS.md)

> "Escolha testes que cobrem as mudanças em vez de executar automaticamente cada harness após cada edição."

Prioridade:
1. Testes unitários/integração focados nas mudanças
2. Testes de regressão do componente impactado
3. Verificações essenciais de compilação/pacote
4. Verificações de segurança/integridade de dados

### 24.2 Estado atual

- Testes existem (`smoke harnesses` mencionados no CHANGELOG)
- Fixtures de migração: `v9→v10` confirmam preservação do estado `is_manual_anchor`
- Testes de política e HTTP: cobrem assets e rotas públicas/admin

### 24.3 Restrições de ambiente

- Build e testes requerem Windows x64 com .NET 10
- Verificações de comportamento do executável Windows não podem ser validadas em ambientes não-Windows
- O CHANGELOG e AGENTS.md exigem que checks pendentes por limitação de ambiente sejam listados explicitamente

### 24.4 Pendências conhecidas de qualidade

- Testes de UI (WinForms) não automatizados
- Cobertura de integração para geração de PDF não verificada
- Comportamento de rede LAN depende de ambiente físico

---

## 25. Problemas arquiteturais

### 25.1 Monolito em AppStore.cs

`AppStore.cs` tem ~3400+ linhas e contém toda a lógica de negócio, SQL, schema, migrações e algoritmos. Isso cria dificuldade de manutenção mas simplifica o deploy (single-file backend).

### 25.2 Ausência de ORM

Uso de SQL bruto (via `Microsoft.Data.Sqlite`). Vantagem: controle total, sem overhead de ORM. Desvantagem: migrações manuais e risco de inconsistências.

### 25.3 SQLite sem concorrência

O `databaseRequestGate` serializa todas as requisições, eliminando paralelismo. Isso é adequado para uso local (1 usuário admin), mas limitaria escala multi-usuário.

### 25.4 Frontend web sem framework

O `app.js` é vanilla JS sem bundler, tipos ou framework. Adequado para aplicação pequena, mas dificulta manutenção em caso de crescimento.

### 25.5 Separação de responsabilidades AppStore/Program

Toda a lógica está em `AppStore.cs`; `Program.cs` só faz roteamento. Mudanças de lógica sempre afetam `AppStore.cs`, criando arquivo de alta churn.

### 25.6 Dependência de e_sqlite3.dll

O executável requer `e_sqlite3.dll` no mesmo diretório. Falta do arquivo causa falha silenciosa ou crash na inicialização. O ZIP de distribuição deve incluí-lo.

---

## 26. Catálogo de problemas conhecidos

### 26.1 Corrigidos em 0.3.0-rc2

| Problema | Causa | Correção |
|---|---|---|
| "O turno 'ABE' não possui horário configurado para 2027-01-03" | `ValidateConfiguredShift()` lançava exceção em duas localizações durante geração de rascunho | Removida a chamada no loop de células bloqueadas; substituída por `continue` no loop pós-solver |
| Rodízio estrito de domingo abortava geração | `throw new InvalidOperationException()` | Convertido para `Console.Error.WriteLine("[warn] ...")` + best-effort |
| Encoding corrompido em mensagens de erro de feriado | Edição via PowerShell sem UTF-8 | 7 strings com chars `Ã¡`, `Ã­` etc. corrigidos |

### 26.2 Bugs ativos conhecidos

| Código | Descrição | Impacto |
|---|---|---|
| — | Semanas de fronteira não completamente avaliadas para 5×2 | Validação conservadora: pode não detectar violações em semanas parciais |
| — | `TargetWorkMinutesPerShift` como minutagem provisória em edição manual sem turno configurado | Horas reportadas podem ser incorretas até configurar o turno |

### 26.3 Limitações não-bug

| Limitação | Descrição |
|---|---|
| Sem multi-tenant | Um banco por instância; para múltiplas empresas, múltiplas instâncias |
| SQLite single-writer | Performance adequada para uso local, não para múltiplos usuários simultâneos |
| Sem sync cloud | Dados ficam locais; backup é manual |
| Dependência de Windows | WinForms requer Windows; a API em si seria portável |
| PDF sem preview | A exportação PDF não tem preview in-app |

---

## 27. Matrizes de dependência

### 27.1 Dependências entre projetos

```
MultiScala.Desktop
    → MultiScala.Infrastructure (PDF, backup, updates, QR, firewall)
    → MultiScala.Api (via HTTP, não referência de projeto)

MultiScala.Api
    → MultiScala.Infrastructure (apenas DatabaseSchemaVersion)

MultiScala.Infrastructure
    → (sem dependências internas)

MultiScala.UpdateHelper
    → MultiScala.Infrastructure (TransactionalUpdateInstaller)
```

### 27.2 Tabelas de banco e seus consumidores

| Tabela | Escrito por | Lido por |
|---|---|---|
| `users` | Setup, AdminAccounts | Auth, Audit |
| `departments` | Dept CRUD | Employee, Group, Staffing, Schedule |
| `employees` | Employee CRUD | Schedule generation, Validation |
| `work_groups` | Group CRUD | Employee, Schedule generation |
| `work_subgroups` | Subgroup CRUD | Employee, Schedule generation |
| `schedules` | Generate, Publish | Validation, Public page |
| `schedule_entries` | Generate, UpdateEntry | Validation, Public page, PDF, Metrics |
| `scheduling_config` | Config CRUD | Generate, Validate |
| `shift_rules` | Config CRUD | Generate, Validate, ResolveShift |
| `shift_exceptions` | Config CRUD | Generate, Validate, ResolveShift |
| `daily_staffing` | Config CRUD | Generate (DemandsFor), Validate |
| `rest_day_rules` | Config CRUD | Generate, Validate |
| `availability` | Availability CRUD | Generate, Validate |
| `absence_categories` | Category CRUD | Generate, Validate, Public |
| `holidays` | Holiday CRUD | Generate, Validate |
| `schedule_holiday_snapshots` | Generate (snapshot) | Validate, Publish, Public |
| `employee_constraints` | Constraint CRUD | Generate (Union-Find, backtrack) |
| `retroactive_rest` | RetroRest CRUD | Generate, Validate |
| `audit_events` | All write ops | Audit log view |

### 27.3 Fluxo de dados: geração → validação → publicação

```
GenerateSchedule()
    ├── Lê: employees, config, shift_rules, shift_exceptions
    ├── Lê: daily_staffing, rest_day_rules, rest_day_rules
    ├── Lê: availability, employee_constraints, retroactive_rest
    ├── Lê: schedule_entries (fonte) se sourceScheduleId
    ├── Lê: schedules+entries published (sunday counts)
    ├── Lê: holidays → congela em schedule_holiday_snapshots
    ├── Escreve: schedules (novo rascunho)
    └── Escreve: schedule_entries

ValidateSchedule()
    ├── Lê: schedule_entries
    ├── Lê: schedule_holiday_snapshots (ou holidays se sem snapshot)
    ├── Lê: scheduling_config
    ├── Lê: daily_staffing, rest_day_rules
    ├── Lê: availability, employee_constraints
    ├── Lê: retroactive_rest
    └── Retorna: ScheduleValidationDto

PublishSchedule()
    ├── Chama ValidateSchedule()
    ├── Se erros: rejeita
    └── Escreve: schedules.status = 'published'
```

---

## 28. Investigação de cenários operacionais

### 28.1 Cenário: primeira configuração do sistema

1. Executar `MultiScala.Desktop.exe`
2. Servidor embarcado inicia na porta admin
3. Tela de setup: nome da empresa, senha Master, caminho do banco
4. Banco criado em `%APPDATA%\MultiScala\multiscala.db`
5. Schema v17 criado com 29 categorias de ausência predefinidas
6. Admin logado; interface principal disponível

### 28.2 Cenário: geração de escala para janeiro de 2027

1. Configurar turnos (aba "Regras de escala" → "Horários por turno e dia")
2. Configurar colaboradores e setores
3. Opcionalmente: configurar folga retroativa por colaborador
4. Clicar "Gerar escala" para Jan/2027
5. Motor executa ~250.000 nós de backtracking
6. Rascunho criado; grade exibida
7. Painel de validação mostra erros/avisos
8. Administrador edita células se necessário
9. Clicar "Publicar": validação completa; se sem erros → publicação

### 28.3 Cenário: edição após publicação

Publicadas são imutáveis. Para fazer correções:
1. Gerar nova escala (proposta) a partir da publicada
2. Editar o novo rascunho
3. Publicar o novo rascunho (a publicação anterior permanece como histórico)

### 28.4 Cenário: colaborador com folga retroativa conflitando com indisponibilidade

1. Folga retroativa determina que colaborador X deve ter folga na quinta-feira
2. Colaborador X tem indisponibilidade bloqueante na sexta (não na quinta)
3. Solver: mantém folga na quinta (ciclo retroativo) + indisponibilidade na sexta conta como off extra
4. Semana tem 3 offs → warning 5×2 (não erro, pois a indisponibilidade é forçada)
5. Administrador pode verificar no painel de validação

### 28.5 Cenário: restauração de backup

1. Admin navega para aba "Backups"
2. Clica "Verificar" no backup desejado → `GET /api/backups/{id}/verify`
3. Recebe confirmação de integridade
4. Clica "Restaurar" → `POST /api/backups/{id}/restore/challenge`
5. Recebe challenge único com expiração
6. Confirma restauração → `POST /api/backups/{id}/restore` com challenge
7. Sistema cria backup preventivo do banco atual
8. Restaura o banco selecionado
9. Invalida todas as sessões ativas
10. Admin precisa fazer login novamente

---

## 29. Índice de funções

### 29.1 `AppStore.cs` — funções principais

| Função | Localização | Descrição |
|---|---|---|
| `ApplyMigrations()` | ~L320–413 | Schema v1→v17 |
| `ExecuteSchema8–17()` | ~L414+ | Migrações individuais |
| `GetUnavailableDates()` | ~L569–598 | Datas bloqueadas por colaborador |
| `GetNonWorkingHolidayDates()` | ~L600–612 | Datas de feriados sem expediente |
| `GetPreferredOffDates()` | ~L614–631 | Datas preferidas/obrigatórias de folga |
| `ResolveShift()` | ~L787–794 | Horário efetivo para (config, date, shiftId) |
| `EffectiveGroupShiftId()` | ~L796–804 | Turno efetivo com inversão mensal |
| `ValidateConfiguredShift()` | ~L817–822 | Lança se turno sem horário (uso em validação) |
| `ValidateConfiguredShiftForValidation()` | ~L824–828 | Adiciona issue em vez de lançar |
| `GetEffectiveHolidays()` | ~L714–732 | Feriados vigentes (lookup ao vivo) |
| `GetHolidayPoliciesForSchedule()` | ~L734–754 | Feriados da escala (usa snapshot se existe) |
| `GenerateSchedule()` | ~L1869–2723 | Geração completa de rascunho |
| `DemandsFor()` | ~L2205–2221 | Demanda diária (inner function de Generate) |
| `ValidateSchedule()` | ~L2843–3350+ | Validação completa |
| `PublishSchedule()` | ~L2736–2778 | Publicação com gate de validação |
| `UpdateScheduleEntry()` | ~L2786–2817 | Edição manual de célula |
| `SetScheduleEntryLock()` | ~L2819–2830 | Bloqueia/desbloqueia célula |

### 29.2 `RetroactiveRestCycle.cs` — funções

| Função | Descrição |
|---|---|
| `GetWeekStart(date)` | Retorna domingo da semana contendo `date` |
| `GetRequiredDay(date, refWeekStart, refDay)` | Dia determinístico do ciclo |
| `GetRequiredDate(date, refWeekStart, refDay)` | Data concreta do dia obrigatório |
| `IsEffective(date, enabled, from, through)` | Ciclo se aplica à data? |
| `ValidateReference()` | Valida que refWeekStart é domingo e refDay é Seg–Sáb |
| `PositiveModulo()` | Módulo que trata negativos |

### 29.3 `AdminApiClient.cs` — métodos principais

| Método | Rota | Descrição |
|---|---|---|
| `GetStatusAsync()` | GET /api/status | Status do servidor |
| `LoginAsync()` | POST /api/auth/login | Autenticação |
| `LogoutAsync()` | POST /api/auth/logout | Logout |
| `GetCurrentUserAsync()` | GET /api/auth/me | Usuário atual |
| `GetDepartmentsAsync()` | GET /api/departments | Listar setores |
| `GetEmployeesAsync()` | GET /api/employees | Listar colaboradores |
| `GetGroupsAsync()` | GET /api/groups | Listar grupos |
| `GetSubgroupsAsync()` | GET /api/groups/{id}/subgroups | Listar subgrupos |
| `GetSchedulingConfigAsync()` | GET /api/scheduling/config | Configuração |
| `SaveSchedulingConfigAsync()` | PUT /api/scheduling/config | Salvar config |
| `GetRetroactiveRestConfigsAsync()` | GET /api/retroactive-rest | Folgas retroativas |
| `SaveRetroactiveRestConfigAsync()` | PUT /api/retroactive-rest/{id} | Salvar retroativa |
| `GenerateScheduleAsync()` | POST /api/schedules/generate | Gerar escala |
| `PublishScheduleAsync()` | POST /api/schedules/{id}/publish | Publicar |
| `UpdateScheduleEntryAsync()` | PATCH /api/schedules/{id}/entries/{eid} | Editar célula |
| `SetScheduleEntryLockAsync()` | PUT /api/schedules/{id}/entries/{eid}/lock | Bloquear célula |

---

## 30. Índice de regras

### 30.1 Regras de geração

| ID | Nome | Fonte de dados | Motor |
|---|---|---|---|
| R01 | 5×2: 2 folgas por semana | `scheduling_config.days_off_per_week` | Backtracking |
| R02 | Indisponibilidade bloqueante → off | `availability.blocks_work` | Pré-processamento |
| R03 | required_off → off | `availability.kind` | Pré-processamento |
| R04 | counts_as_ordinary_day_off | `absence_categories` | Contagem 5×2 |
| R05 | Dimensionamento mínimo | `daily_staffing.required_workers` | DemandsFor + best-effort |
| R06 | Dimensionamento máximo | `daily_staffing.maximum_workers` | DemandsFor + backtrack |
| R07 | Máx folgas por dia da semana | `rest_day_rules.maximum_off` | Backtracking |
| R08 | Mín folgas por dia da semana | `rest_day_rules.minimum_off` | Backtracking |
| R09 | Limite de domingo | `sunday_staffing` | DemandsFor |
| R10 | must_not_share_off | `employee_constraints` | Backtracking |
| R11 | must_work_together | `employee_constraints` | Union-Find |
| R12 | Feriado sem expediente | `holidays.work_allowed = 0` | Forçado pós-solver |
| R13 | Folga retroativa | `retroactive_rest` | Pré-filtragem de opções |
| R14 | Rodízio estrito domingo | `strict_sunday_rotation` | Pré-ordenação |
| R15 | sync_schedules | `work_groups.sync_schedules` | Union-Find |
| R16 | sync_sunday | `work_subgroups.sync_sunday` | Reconciliação pós-solver |
| R17 | Células bloqueadas | `is_locked` | Excluídas do backtracking |
| R18 | Âncoras manuais | `is_manual_anchor` | Tratadas como bloqueadas |
| R19 | Colaborador inativo | `employees.active = 0` | Excluído |
| R20 | Vigência de vínculo | `employment_start/end_date` | Excluído fora do período |

### 30.2 Regras de validação

| Código | Regra | Severidade | Bloqueia publicação |
|---|---|---|---|
| E001 | 5×2 violado | error | Sim |
| E002 | Indisponibilidade bloqueante escalada | error | Sim |
| E003 | Feriado fechado com colaborador escalado | error | Sim |
| E004 | must_not_share_off violado | error | Sim |
| E005 | Colaborador ausente do mês | error | Sim |
| E006 | Duplicata de entrada | error | Sim |
| E007 | Folga retroativa divergente (não bloqueada) | warning | Não |
| E008 | Dimensionamento diário insuficiente | warning | Não |
| E009 | Dimensionamento diário em excesso | warning | Não |
| E010 | Máx folgas por dia violado | error | Sim |
| E011 | Mín folgas por dia violado | error | Sim |
| E012 | Rodízio domingo fora de ordem | warning | Não |
| E013 | Dimensionamento domingo insuficiente | warning | Não |
| E014 | Dimensionamento domingo em excesso | warning | Não |
| E015 | Mínimo de grupo/subgrupo violado | warning | Não |
| E016 | Máximo de grupo/subgrupo violado | warning | Não |
| E017 | Máx dias consecutivos excedido | warning | Não |
| E018 | Interjornada insuficiente | warning | Não |
| A001–A005 | Métricas de horas informativas | warning | Não |

---

## 31. Índice de arquivos

### 31.1 Arquivos por relevância técnica

| Prioridade | Arquivo | Por que é crítico |
|---|---|---|
| ★★★★★ | `src/MultiScala.Api/AppStore.cs` | Todo o motor de negócio (3400+ linhas) |
| ★★★★★ | `src/MultiScala.Api/Program.cs` | Todos os endpoints HTTP |
| ★★★★ | `src/MultiScala.Api/Models.cs` | Contrato de dados da API |
| ★★★★ | `src/MultiScala.Desktop/MainForm.cs` | Janela principal e startup |
| ★★★★ | `src/MultiScala.Desktop/AdministrationTabs.cs` | Todas as abas de config |
| ★★★ | `src/MultiScala.Api/RetroactiveRestCycle.cs` | Lógica do ciclo retroativo |
| ★★★ | `src/MultiScala.Desktop/AdminApiClient.cs` | Interface HTTP do desktop |
| ★★★ | `src/MultiScala.Desktop/AppModels.cs` | DTOs do desktop |
| ★★★ | `src/MultiScala.Infrastructure/DatabaseSchemaVersion.cs` | Versão do schema |
| ★★ | `src/MultiScala.Desktop/ValidationCatalogTab.cs` | Catálogo de validações |
| ★★ | `src/MultiScala.Desktop/ValidationCodeCatalog.cs` | Códigos E001–E023 |
| ★★ | `src/MultiScala.Infrastructure/SchedulePdfExportService.cs` | Exportação PDF |
| ★★ | `src/MultiScala.Infrastructure/DatabaseBackupService.cs` | Backup/restore |
| ★★ | `src/MultiScala.Infrastructure/GitHubUpdateClient.cs` | Atualizações |
| ★★ | `src/MultiScala.Api/wwwroot/public/public.js` | Página pública |
| ★★ | `src/MultiScala.Api/wwwroot/app.js` | Frontend administrativo |
| ★ | `src/MultiScala.Api/Security.cs` | Autenticação e sessões |
| ★ | `src/MultiScala.Infrastructure/WindowsFirewallManager.cs` | Firewall |
| ★ | `src/MultiScala.Infrastructure/QrCodeService.cs` | QR code |
| ★ | `src/MultiScala.Infrastructure/TransactionalUpdateInstaller.cs` | Atualização transacional |

---

## 32. Matriz de validação de cobertura

### 32.1 Funcionalidades vs estado de implementação

| Funcionalidade | Implementado | Testado | Notas |
|---|---|---|---|
| Geração 5×2 | ✅ | Parcial | Smoke harnesses existem |
| Backtracking 250K nós | ✅ | Parcial | Comportamento de timeout não testado exaustivamente |
| Folga retroativa | ✅ | Sim | Fixtures v9→v10 |
| Rodízio domingo | ✅ | Parcial | |
| Rodízio estrito domingo | ✅ | Parcial | |
| Dimensionamento diário | ✅ | Parcial | |
| Regras por dia da semana | ✅ | Parcial | |
| Feriados com snapshot | ✅ | Sim | |
| sync_schedules | ✅ | Parcial | |
| sync_sunday | ✅ | Parcial | |
| Union-Find (must_work_together) | ✅ | Parcial | |
| must_not_share_off | ✅ | Parcial | |
| Categorias de ausência | ✅ | Parcial | |
| Publicação com gate | ✅ | Parcial | |
| Edição manual + âncora | ✅ | Parcial | |
| Best-effort geração | ✅ | Sim | CHANGELOG confirma |
| Exportação PDF | ✅ | Não verificado | Dependência de ambiente |
| QR code | ✅ | Não verificado | Dependência de ambiente |
| Backup/restore challenge-response | ✅ | Parcial | |
| Atualização com ECDSA | ✅ | Não verificado | Dependência de GitHub |
| Consulta pública responsiva | ✅ | Sim | CHANGELOG confirma teste em browser |
| Firewall Windows | ✅ | Não verificado | Dependência de ambiente |
| Inversão mensal de turno | ✅ | Parcial | |
| Multi-turno por dia | ✅ | Parcial | |
| Importação catálogo nacional | ✅ | Não verificado | |
| Ajuda integrada (11 tópicos) | ✅ | Não verificado | |
| Auditoria | ✅ | Parcial | |

### 32.2 Requisitos da spec vs implementação

| Seção spec | Status | Notas |
|---|---|---|
| Portabilidade Windows | ✅ | ZIP sem instalação |
| SQLite local | ✅ | Schema v17, WAL |
| Sem hosting externo | ✅ | Servidor embarcado |
| 5×2 regime | ✅ | |
| Folga retroativa individual | ✅ | Por colaborador |
| Rodízio estrito domingo | ✅ | Melhor esforço quando impossível |
| Grupos/subgrupos | ✅ | Com min/max/sync |
| Turnos múltiplos | ✅ | |
| Feriados com política por setor | ✅ | |
| Consulta pública separada | ✅ | Surface isolation |
| Exportação PDF | ✅ | |
| Backup/restore | ✅ | |
| Atualização segura | ✅ | ECDSA |
| Ciclos independentes por sábado/outros dias | ⚠️ Parcial | Especificado em AprimoramentoMotorEscalas.md |
| Regras de feriados avançadas | ⚠️ Parcial | |
| Consulta visual de previsões | ❌ Pendente | |
| Sugestões de conflito | ❌ Pendente | |

---

## Apêndice A: Glossário de termos técnicos

| Termo | Definição |
|---|---|
| **5×2** | Regime de trabalho com 5 dias de trabalho e 2 de folga por semana |
| **Âncora manual** | Célula editada manualmente pelo admin; `is_manual_anchor = 1` |
| **Backtracking** | Algoritmo de busca com retrocesso para encontrar combinação de folgas válida |
| **Best-effort** | Geração continua mesmo com falhas, produzindo melhor rascunho possível |
| **Célula bloqueada** | Entrada com `is_locked = 1`; preservada em qualquer replanejamento |
| **Componente Union-Find** | Grupo de colaboradores que compartilham mesmos dias de folga |
| **Folga retroativa** | Sistema de rodízio semanal determinístico: Sáb→Sex→Qui→Qua→Ter→Seg |
| **Rascunho** | Escala com status = 'draft'; editável |
| **Publicada** | Escala com status = 'published'; imutável, passou validação completa |
| **Semana âncora** | Domingo de referência para o ciclo de folga retroativa |
| **Snapshot** | Cópia imutável da política de feriados no momento da geração (`schedule_holiday_snapshots`) |
| **sync_schedules** | Flag de grupo: todos os membros compartilham mesmos dias de folga |
| **sync_sunday** | Flag de subgrupo: todos os membros têm mesmo status de domingo |
| **Union-Find** | Estrutura de dados para agrupar colaboradores com `must_work_together` |
| **WAL** | Write-Ahead Logging; modo SQLite para melhor concorrência de leitura |

---

## Apêndice B: Fluxo de dados — schema de feriados

```mermaid
flowchart LR
    H[holidays table] -->|no momento da geração| S[schedule_holiday_snapshots]
    S -->|validação usa snapshot| V[ValidateSchedule]
    S -->|publicação usa snapshot| P[PublishSchedule]
    H -->|se sem snapshot| V
    S -->|página pública usa snapshot| PUB[Consulta pública]
    S -->|PDF usa snapshot| PDF[Exportação PDF]
```

**Garantia:** Alterar um feriado após a geração de uma escala não afeta o comportamento daquela escala (snapshot imutável).

---

## Apêndice C: Contrato HTTP completo — resumo de tipos

### Tipos de request/response

```typescript
// Setup
SetupRequest { MasterName, Password, CompanyName, DatabasePath? }
LoginRequest { Username, Password }

// Colaboradores
EmployeeDto { Id, Name, DepartmentId?, DepartmentName?, WeeklyMinutes, Active,
              GroupId?, SubgroupId?, ContractWeeklyMinutes?,
              EmploymentStartDate?, EmploymentEndDate? }

// Configuração
SchedulingConfigDto {
  WeeklyMinutes, DaysOffPerWeek, TargetWorkMinutesPerShift,
  SundayStaffing?, MaxConsecutiveWorkDays?,
  DailyStaffing: DailyStaffingDto[],
  Shifts: ShiftRuleDto[],
  ShiftExceptions?: ShiftExceptionDto[],
  RestDayRules?: RestDayRuleDto[],
  StrictSundayRotation: bool
}

// Entrada de escala
ScheduleEntryDto {
  Id, EmployeeId, EmployeeName, Date, Status,
  StartTime?, BreakStartTime?, BreakEndTime?, EndTime?,
  BreakMinutes?, ScheduledMinutes?,
  IsLocked, ShiftId, IsManualAnchor,
  CategoryAbbreviation?, CategoryColor?
}

// Validação
ScheduleValidationDto {
  IsValid, CheckedCompleteWeeks, BoundaryWeeksNotFullyEvaluated,
  Scope, Issues: ScheduleValidationIssue[],
  EmployeeMetrics?: EmployeeScheduleMetricsDto[]
}

ScheduleValidationIssue { Code, Severity, Message, EmployeeId?, Date? }

EmployeeScheduleMetricsDto {
  EmployeeId, EmployeeName, MinutesScheduledInMonth,
  MinutesContractedPerWeek, MinutesDifferenceFromMonthEstimate,
  WorkDays, OffDays, SundaysWorked, HolidaysWorked,
  VacationDays, SpecialOccurrenceDays,
  MinimumRestMinutesObserved, MinimumDailyRestMinutes?,
  WeeklyRestMinutes?, MaximumDailyMinutes, MaximumWeeklyMinutes
}

// Grupos
WorkGroupDto {
  Id, Name, DepartmentId, MinStaff?, MaxStaff?,
  MonthlyInvert, ShiftId?, AlternateShiftId?,
  ContractWeeklyMinutes?, SyncSchedules
}

SubgroupDto { Id, Name, GroupId, MinStaff?, MaxStaff?, SyncSunday }

// Folga retroativa
RetroactiveRestDto {
  EmployeeId, Enabled, ReferenceDay, ReferenceWeekStart,
  EffectiveFrom?, EffectiveThrough?, UpdatedAt
}

// Restrições
EmployeeConstraintDto { Id, EmployeeId, RelatedEmployeeId, Kind }
// Kind: 'must_work_together' | 'must_not_share_off'

// Feriados
HolidayDto {
  Id, Date, Name, Kind, WorkAllowed,
  DepartmentId?, DepartmentName?, IsActive,
  RequiredWorkers?, MaximumWorkers?,
  SpecialStartTime?, SpecialEndTime?, SpecialBreakMinutes?
}

// Backup
BackupInfoDto { Id, CreatedAtUtc, SizeBytes }
BackupRestoreChallengeDto { Challenge, ExpiresAt }
```

---

*Relatório gerado automaticamente por análise estática completa do repositório MultiScala em 2026-12-15.*  
*Versão documentada: 0.3.0-rc2 — build de avaliação.*
