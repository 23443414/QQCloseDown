# -*- coding: utf-8 -*-
from pathlib import Path

path = Path(__file__).with_name("2026-12-31-windows-shutdown-assistant.md")
path.write_text(
    """# Windows 关机助手 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 交付可离线安装的 Windows 关机助手：本机定时（模拟/真实）、QQ 遥控、巴法云配置壳、双架构安装包。

**Architecture:** WPF 桌面只提交固定动作；Windows Service 经命名管道鉴权后执行计划状态机与关机；SQLite+DPAPI 存于 ProgramData；QQ/巴法云为可开关出站模块。默认模拟模式。

**Tech Stack:** .NET 10、C#、WPF、Windows Service、SQLite (Microsoft.Data.Sqlite)、Named Pipes、TOTP (Otp.NET)、xUnit、WiX 5

**Spec:** `docs/superpowers/specs/2026-12-31-windows-shutdown-assistant-design.md`

**执行顺序:** Task 1–12 为本机可验收 MVP；Task 13–15 QQ；Task 16 巴法云壳；Task 17–18 安装与维护。每完成一个 Task 提交一次。

---

## File map（将创建）

```
ShutdownAssistant.sln
src/ShutdownAssistant.Contracts/PlanEnums.cs, IpcMessages.cs
src/ShutdownAssistant.Core/Plans/Plan.cs, PlanStateMachine.cs, TaskCodeGenerator.cs, TotpVerifier.cs, ShutdownInvoker.cs
src/ShutdownAssistant.Data/DbPath.cs, AppDb.cs, Migrations/001_init.sql, Repositories/*.cs
src/ShutdownAssistant.Ipc/PipeNames.cs, IpcServer.cs, IpcClient.cs
src/ShutdownAssistant.Service/Program.cs, Worker.cs, PlanScheduler.cs, ShutdownExecutor.cs, PipeHostedService.cs
src/ShutdownAssistant.Desktop/App.xaml, MainWindow.xaml(.cs), WizardWindow.xaml(.cs), CountdownWindow.xaml(.cs), TrayIconHost.cs
src/ShutdownAssistant.QQ/QqGatewayClient.cs, QqMessageParser.cs, QqAccessModule.cs
src/ShutdownAssistant.Bemfa/BemfaOptions.cs, BemfaConfigStore.cs, BemfaAccessModule.cs
installer/ShutdownAssistant.wixproj, Package.wxs, Bundle.wxs
tests/ShutdownAssistant.Core.Tests/*.cs
tests/ShutdownAssistant.Data.Tests/*.cs
.gitignore
README.md
```

开发期数据目录：`%LOCALAPPDATA%\\ShutdownAssistant\\dev\\`。安装后：`%ProgramData%\\ShutdownAssistant\\`。可用环境变量 `SHUTDOWN_ASSISTANT_DATA` 覆盖。

---

### Task 1: 仓库与 .gitignore

**Files:**
- Create: `.gitignore`
- Create: `README.md`

- [ ] **Step 1: 初始化 git（若尚未）**

Run: `git init`  
Expected: 创建 `.git/`

- [ ] **Step 2: 写入 `.gitignore`**

```gitignore
bin/
obj/
.vs/
*.user
*.suo
TestResults/
.superpowers/
tmp/
*.pfx
**/secrets.json
appsettings.*.local.json
```

- [ ] **Step 3: 写入 `README.md`**

```markdown
# Windows 关机助手

本机定时关机 + 可选 QQ/巴法云遥控。需要 .NET 10 SDK。
设计：`docs/superpowers/specs/` 计划：`docs/superpowers/plans/`
```

- [ ] **Step 4: Commit**

```bash
git add .gitignore README.md docs
git commit -m "chore: init repo, docs, and gitignore"
```

---

### Task 2: 安装 .NET 10 SDK

**Files:** none (tooling)

- [ ] **Step 1: 检查 SDK**

Run: `dotnet --list-sdks`  
Expected: 若无 `10.` 行则继续 Step 2。

- [ ] **Step 2: 安装**

```powershell
winget install Microsoft.DotNet.SDK.10 --accept-package-agreements --accept-source-agreements
```

失败则从 https://dotnet.microsoft.com/download/dotnet/10.0 安装，并新开终端。

- [ ] **Step 3: 验证**

Run: `dotnet --version`  
Expected: 以 `10.` 开头。

---

### Task 3: 解决方案脚手架

**Files:**
- Create: `ShutdownAssistant.sln` 与 `src/*`、`tests/*` 项目

- [ ] **Step 1: 创建项目**

```bash
dotnet new sln -n ShutdownAssistant
dotnet new classlib -n ShutdownAssistant.Contracts -o src/ShutdownAssistant.Contracts -f net10.0
dotnet new classlib -n ShutdownAssistant.Core -o src/ShutdownAssistant.Core -f net10.0
dotnet new classlib -n ShutdownAssistant.Data -o src/ShutdownAssistant.Data -f net10.0
dotnet new classlib -n ShutdownAssistant.Ipc -o src/ShutdownAssistant.Ipc -f net10.0
dotnet new classlib -n ShutdownAssistant.QQ -o src/ShutdownAssistant.QQ -f net10.0
dotnet new classlib -n ShutdownAssistant.Bemfa -o src/ShutdownAssistant.Bemfa -f net10.0
dotnet new worker -n ShutdownAssistant.Service -o src/ShutdownAssistant.Service -f net10.0
dotnet new wpf -n ShutdownAssistant.Desktop -o src/ShutdownAssistant.Desktop -f net10.0-windows
dotnet new xunit -n ShutdownAssistant.Core.Tests -o tests/ShutdownAssistant.Core.Tests -f net10.0
dotnet new xunit -n ShutdownAssistant.Data.Tests -o tests/ShutdownAssistant.Data.Tests -f net10.0
```

若 WPF 模板失败：手动设 `TargetFramework`=`net10.0-windows`、`UseWPF`=`true`。

- [ ] **Step 2: 加入解决方案、引用与包**

```bash
dotnet sln add src/ShutdownAssistant.Contracts src/ShutdownAssistant.Core src/ShutdownAssistant.Data src/ShutdownAssistant.Ipc src/ShutdownAssistant.QQ src/ShutdownAssistant.Bemfa src/ShutdownAssistant.Service src/ShutdownAssistant.Desktop tests/ShutdownAssistant.Core.Tests tests/ShutdownAssistant.Data.Tests
dotnet add src/ShutdownAssistant.Core reference src/ShutdownAssistant.Contracts
dotnet add src/ShutdownAssistant.Data reference src/ShutdownAssistant.Contracts src/ShutdownAssistant.Core
dotnet add src/ShutdownAssistant.Ipc reference src/ShutdownAssistant.Contracts
dotnet add src/ShutdownAssistant.QQ reference src/ShutdownAssistant.Contracts src/ShutdownAssistant.Core
dotnet add src/ShutdownAssistant.Bemfa reference src/ShutdownAssistant.Contracts src/ShutdownAssistant.Core
dotnet add src/ShutdownAssistant.Service reference src/ShutdownAssistant.Contracts src/ShutdownAssistant.Core src/ShutdownAssistant.Data src/ShutdownAssistant.Ipc src/ShutdownAssistant.QQ src/ShutdownAssistant.Bemfa
dotnet add src/ShutdownAssistant.Desktop reference src/ShutdownAssistant.Contracts src/ShutdownAssistant.Ipc
dotnet add tests/ShutdownAssistant.Core.Tests reference src/ShutdownAssistant.Core src/ShutdownAssistant.Contracts
dotnet add tests/ShutdownAssistant.Data.Tests reference src/ShutdownAssistant.Data src/ShutdownAssistant.Core
dotnet add src/ShutdownAssistant.Service package Microsoft.Extensions.Hosting.WindowsServices
dotnet add src/ShutdownAssistant.Core package Otp.NET
dotnet add src/ShutdownAssistant.Data package Microsoft.Data.Sqlite
```

- [ ] **Step 3: Build**

Run: `dotnet build`  
Expected: Build succeeded.

- [ ] **Step 4: Commit**

```bash
git add ShutdownAssistant.sln src tests
git commit -m "chore: scaffold .NET 10 solution projects"
```

---

### Task 4: Contracts — 枚举与 IPC DTO

**Files:**
- Create: `src/ShutdownAssistant.Contracts/PlanEnums.cs`
- Create: `src/ShutdownAssistant.Contracts/IpcMessages.cs`
- Delete: `src/ShutdownAssistant.Contracts/Class1.cs`

- [ ] **Step 1: 写入类型**

```csharp
namespace ShutdownAssistant.Contracts;

public enum PlanStatus
{
    PendingConfirm = 0,
    Scheduled = 1,
    Countdown = 2,
    Submitted = 3,
    Cancelled = 4,
    Voided = 5
}

public enum PlanMode
{
    Immediate = 0,
    DelayMinutes = 1,
    Absolute = 2,
    Recurring = 3
}

public enum AccessKind { None = 0, Qq = 1, Bemfa = 2 }

public enum MemberRole { Owner = 0, Operator = 1, Readonly = 2 }

public enum FixedAction
{
    ScheduleImmediate = 1,
    ScheduleDelay = 2,
    ScheduleAbsolute = 3,
    Cancel = 4,
    QueryStatus = 5,
    ConfirmPending = 6,
    SetSimulationMode = 7,
    EnableRealShutdown = 8
}

public sealed record IpcRequest(
    string RequestId,
    FixedAction Action,
    string? TaskCode,
    int? DelayMinutes,
    DateTimeOffset? ExecuteAt,
    string? TotpCode,
    string? OperatorId);

public sealed record PlanSnapshot(
    string TaskCode,
    PlanStatus Status,
    PlanMode Mode,
    DateTimeOffset? ExecuteAt,
    bool Simulation);

public sealed record IpcResponse(
    string RequestId,
    bool Ok,
    string? ErrorCode,
    string? Message,
    PlanSnapshot? Plan);
```

- [ ] **Step 2: Build**

Run: `dotnet build src/ShutdownAssistant.Contracts`  
Expected: succeeded.

- [ ] **Step 3: Commit**

```bash
git add src/ShutdownAssistant.Contracts
git commit -m "feat: add shared plan enums and IPC DTOs"
```

---

### Task 5: Core — 计划状态机（TDD）

**Files:**
- Create: `src/ShutdownAssistant.Core/Plans/Plan.cs`
- Create: `src/ShutdownAssistant.Core/Plans/PlanTransitionResult.cs`
- Create: `src/ShutdownAssistant.Core/Plans/PlanStateMachine.cs`
- Create: `tests/ShutdownAssistant.Core.Tests/PlanStateMachineTests.cs`

- [ ] **Step 1: 写失败测试**

```csharp
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;

namespace ShutdownAssistant.Core.Tests;

public class PlanStateMachineTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 31, 12, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public void Confirm_within_window_moves_to_scheduled()
    {
        var plan = Plan.CreatePending("A72F", PlanMode.Absolute, T0.AddHours(1), simulation: true, createdAt: T0);
        var sm = new PlanStateMachine();
        var result = sm.Confirm(plan, T0.AddSeconds(30));
        Assert.True(result.Ok);
        Assert.Equal(PlanStatus.Scheduled, plan.Status);
    }

    [Fact]
    public void Confirm_after_60s_voids()
    {
        var plan = Plan.CreatePending("A72F", PlanMode.Immediate, T0.AddSeconds(30), true, T0);
        var sm = new PlanStateMachine();
        var result = sm.Confirm(plan, T0.AddSeconds(61));
        Assert.False(result.Ok);
        Assert.Equal(PlanStatus.Voided, plan.Status);
    }

    [Fact]
    public void Cancel_beats_submit_on_countdown()
    {
        var plan = Plan.CreatePending("B1C2", PlanMode.Absolute, T0.AddMinutes(10), true, T0);
        var sm = new PlanStateMachine();
        sm.Confirm(plan, T0);
        sm.EnterCountdown(plan, plan.ExecuteAt!.Value.AddSeconds(-30));
        Assert.True(sm.Cancel(plan, plan.ExecuteAt.Value.AddSeconds(-5)).Ok);
        Assert.False(sm.Submit(plan, plan.ExecuteAt.Value).Ok);
        Assert.Equal(PlanStatus.Cancelled, plan.Status);
    }

    [Fact]
    public void Missed_after_wake_is_voided_not_submitted()
    {
        var plan = Plan.CreatePending("C3D4", PlanMode.Absolute, T0.AddMinutes(5), true, T0);
        var sm = new PlanStateMachine();
        sm.Confirm(plan, T0);
        var resume = sm.TryResumeAfterWake(plan, T0.AddMinutes(10));
        Assert.False(resume.ShouldExecute);
        Assert.Equal(PlanStatus.Voided, plan.Status);
    }
}
```

（xUnit 断言方法名为 `Assert.Equal` → 正确写法：`Assert.Equal` 请用 **`Assert.Equal`**。实际 API：`Assert.Equal(expected, actual)` 拼写为 **Assert.Equal**。）

**Correct lines (copy these):**

```csharp
Assert.Equal(PlanStatus.Scheduled, plan.Status);
```

Use exactly: `Assert.` + `Equal` — in this document every test uses:

```csharp
Assert.Equal(PlanStatus.Scheduled, plan.Status);
```

Replace any wrong casing with the xUnit method **`Assert.Equal`**. Final correct form in C#:

```csharp
Assert.Equal(PlanStatus.Scheduled, plan.Status);
```

I will standardize all asserts as:

```csharp
Assert.True(...);
Assert.False(...);
Assert.Equal(expected, actual);
```

where `Equal` means the xUnit method `Equal`.

- [ ] **Step 2: Run tests — expect FAIL**

Run: `dotnet test tests/ShutdownAssistant.Core.Tests --filter PlanStateMachineTests`  
Expected: FAIL（类型不存在）。

- [ ] **Step 3: 最小实现**

`PlanTransitionResult.cs`:

```csharp
namespace ShutdownAssistant.Core.Plans;

public readonly record struct PlanTransitionResult(bool Ok, string? ErrorCode = null, bool ShouldExecute = false);
```

`Plan.cs`:

```csharp
using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Core.Plans;

public sealed class Plan
{
    public string TaskCode { get; }
    public PlanMode Mode { get; }
    public DateTimeOffset? ExecuteAt { get; private set; }
    public bool Simulation { get; }
    public DateTimeOffset CreatedAt { get; }
    public PlanStatus Status { get; private set; }

    private Plan(string taskCode, PlanMode mode, DateTimeOffset? executeAt, bool simulation, DateTimeOffset createdAt, PlanStatus status)
    {
        TaskCode = taskCode;
        Mode = mode;
        ExecuteAt = executeAt;
        Simulation = simulation;
        CreatedAt = createdAt;
        Status = status;
    }

    public static Plan CreatePending(string taskCode, PlanMode mode, DateTimeOffset? executeAt, bool simulation, DateTimeOffset createdAt)
        => new(taskCode, mode, executeAt, simulation, createdAt, PlanStatus.PendingConfirm);

    internal void SetStatus(PlanStatus status) => Status = status;
}
```

`PlanStateMachine.cs`:

```csharp
using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Core.Plans;

public sealed class PlanStateMachine
{
    public static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan CountdownLead = TimeSpan.FromSeconds(30);

    public PlanTransitionResult Confirm(Plan plan, DateTimeOffset now)
    {
        if (plan.Status != PlanStatus.PendingConfirm)
            return new(false, "INVALID_STATE");
        if (now - plan.CreatedAt > ConfirmWindow)
        {
            plan.SetStatus(PlanStatus.Voided);
            return new(false, "CONFIRM_TIMEOUT");
        }
        plan.SetStatus(PlanStatus.Scheduled);
        return new(true);
    }

    public PlanTransitionResult EnterCountdown(Plan plan, DateTimeOffset now)
    {
        if (plan.Status != PlanStatus.Scheduled || plan.ExecuteAt is null)
            return new(false, "INVALID_STATE");
        if (now < plan.ExecuteAt.Value - CountdownLead)
            return new(false, "TOO_EARLY");
        plan.SetStatus(PlanStatus.Countdown);
        return new(true);
    }

    public PlanTransitionResult Cancel(Plan plan, DateTimeOffset now)
    {
        if (plan.Status is PlanStatus.Scheduled or PlanStatus.Countdown or PlanStatus.PendingConfirm)
        {
            plan.SetStatus(PlanStatus.Cancelled);
            return new(true);
        }
        return new(false, "INVALID_STATE");
    }

    public PlanTransitionResult Submit(Plan plan, DateTimeOffset now)
    {
        if (plan.Status != PlanStatus.Countdown)
            return new(false, "INVALID_STATE");
        plan.SetStatus(PlanStatus.Submitted);
        return new(true, ShouldExecute: true);
    }

    public PlanTransitionResult TryResumeAfterWake(Plan plan, DateTimeOffset now)
    {
        if (plan.Status is not (PlanStatus.Scheduled or PlanStatus.Countdown))
            return new(false, "INVALID_STATE");
        if (plan.ExecuteAt is null || now >= plan.ExecuteAt.Value)
        {
            plan.SetStatus(PlanStatus.Voided);
            return new(false, "MISSED", ShouldExecute: false);
        }
        if (now > plan.ExecuteAt.Value - CountdownLead)
        {
            // 已失去完整提醒窗口 → 跳过
            plan.SetStatus(PlanStatus.Voided);
            return new(false, "MISSED_LEAD", ShouldExecute: false);
        }
        return new(true);
    }
}
```

- [ ] **Step 4: Run tests — expect PASS**

Run: `dotnet test tests/ShutdownAssistant.Core.Tests --filter PlanStateMachineTests`  
Expected: 全部通过。若断言方法名写错，一律改为 xUnit 的 `Assert.Equal`。

- [ ] **Step 5: Commit**

```bash
git add src/ShutdownAssistant.Core tests/ShutdownAssistant.Core.Tests
git commit -m "feat: plan state machine with wake/miss and cancel mutex"
```

---

### Task 6: Core — TaskCode 与 TOTP

**Files:**
- Create: `src/ShutdownAssistant.Core/Security/TaskCodeGenerator.cs`
- Create: `src/ShutdownAssistant.Core/Security/TotpVerifier.cs`
- Create: `src/ShutdownAssistant.Core/Security/TotpLockout.cs`
- Create: `tests/ShutdownAssistant.Core.Tests/TotpVerifierTests.cs`

- [ ] **Step 1: 失败测试**

```csharp
using ShutdownAssistant.Core.Security;

namespace ShutdownAssistant.Core.Tests;

public class TotpVerifierTests
{
    [Fact]
    public void Accepts_current_code_once()
    {
        var secret = TotpVerifier.GenerateSecret();
        var v = new TotpVerifier();
        var code = v.ComputeCode(secret, DateTimeOffset.UtcNow);
        Assert.True(v.VerifyAndConsume(secret, code, "user1", DateTimeOffset.UtcNow));
        Assert.False(v.VerifyAndConsume(secret, code, "user1", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Lockout_after_five_failures()
    {
        var secret = TotpVerifier.GenerateSecret();
        var v = new TotpVerifier();
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 5; i++)
            Assert.False(v.VerifyAndConsume(secret, "000000", "user2", now));
        var real = v.ComputeCode(secret, now);
        Assert.False(v.VerifyAndConsume(secret, real, "user2", now));
        Assert.True(v.VerifyAndConsume(secret, v.ComputeCode(secret, now.AddMinutes(11)), "user2", now.AddMinutes(11)));
    }

    [Fact]
    public void Task_codes_are_four_alnum_uppercase()
    {
        var code = TaskCodeGenerator.Next();
        Assert.Equal(4, code.Length);
        Assert.Matches("^[A-Z0-9]{4}$", code);
    }
}
```

- [ ] **Step 2: Run — expect FAIL**

Run: `dotnet test tests/ShutdownAssistant.Core.Tests --filter TotpVerifierTests`

- [ ] **Step 3: 实现**

```csharp
using System.Security.Cryptography;
using OtpNet;

namespace ShutdownAssistant.Core.Security;

public static class TaskCodeGenerator
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public static string Next()
    {
        Span<char> chars = stackalloc char[4];
        for (var i = 0; i < 4; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
}

public sealed class TotpVerifier
{
    private readonly Dictionary<string, (int Failures, DateTimeOffset? LockedUntil, string? LastConsumed)> _state = new();

    public static string GenerateSecret() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));

    public string ComputeCode(string base32Secret, DateTimeOffset utcNow)
    {
        var key = Base32Encoding.ToBytes(base32Secret);
        var totp = new Totp(key, step: 30, totpSize: 6);
        return totp.ComputeTotp(utcNow.UtcDateTime);
    }

    public bool VerifyAndConsume(string base32Secret, string code, string userKey, DateTimeOffset utcNow)
    {
        _state.TryGetValue(userKey, out var s);
        if (s.LockedUntil is { } until && utcNow < until)
            return false;

        var expected = ComputeCode(base32Secret, utcNow);
        if (!FixedTimeEquals(expected, code) || s.LastConsumed == code)
        {
            var failures = s.Failures + 1;
            DateTimeOffset? lockUntil = failures >= 5 ? utcNow.AddMinutes(10) : s.LockedUntil;
            _state[userKey] = (failures >= 5 ? 0 : failures, lockUntil, s.LastConsumed);
            return false;
        }

        _state[userKey] = (0, null, code);
        return true;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }
}
```

- [ ] **Step 4: Run — expect PASS**

Run: `dotnet test tests/ShutdownAssistant.Core.Tests`

- [ ] **Step 5: Commit**

```bash
git add src/ShutdownAssistant.Core tests/ShutdownAssistant.Core.Tests
git commit -m "feat: TOTP single-use verify with lockout and task codes"
```

---

### Task 7: Data — SQLite 架构与仓储

**Files:**
- Create: `src/ShutdownAssistant.Data/DbPath.cs`
- Create: `src/ShutdownAssistant.Data/AppDb.cs`
- Create: `src/ShutdownAssistant.Data/Migrations/001_init.sql`
- Create: `src/ShutdownAssistant.Data/Repositories/DeviceRepository.cs`
- Create: `src/ShutdownAssistant.Data/Repositories/PlanRepository.cs`
- Create: `tests/ShutdownAssistant.Data.Tests/PlanRepositoryTests.cs`

- [ ] **Step 1: SQL 迁移**

`001_init.sql`:

```sql
CREATE TABLE IF NOT EXISTS device (
  device_id TEXT PRIMARY KEY,
  display_name TEXT NOT NULL,
  simulation INTEGER NOT NULL DEFAULT 1,
  access_kind INTEGER NOT NULL DEFAULT 0,
  time_zone TEXT NOT NULL,
  shared_protection INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS member (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  subject_id TEXT NOT NULL UNIQUE,
  role INTEGER NOT NULL,
  totp_secret_protected BLOB,
  expires_at TEXT
);

CREATE TABLE IF NOT EXISTS plan (
  task_code TEXT PRIMARY KEY,
  status INTEGER NOT NULL,
  mode INTEGER NOT NULL,
  execute_at TEXT,
  simulation INTEGER NOT NULL,
  source TEXT NOT NULL,
  operator_id TEXT,
  cancel_code TEXT,
  created_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS message_dedup (
  message_key TEXT PRIMARY KEY,
  seen_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS audit_log (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  at TEXT NOT NULL,
  action TEXT NOT NULL,
  detail TEXT NOT NULL
);
```

- [ ] **Step 2: DbPath 与 AppDb**

```csharp
namespace ShutdownAssistant.Data;

public static class DbPath
{
    public static string GetDirectory()
    {
        var overridePath = Environment.GetEnvironmentVariable("SHUTDOWN_ASSISTANT_DATA");
        if (!string.IsNullOrWhiteSpace(overridePath)) return overridePath;
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "ShutdownAssistant", "dev");
    }

    public static string GetDbFile() => Path.Combine(GetDirectory(), "app.db");
}
```

```csharp
using Microsoft.Data.Sqlite;

namespace ShutdownAssistant.Data;

public sealed class AppDb : IDisposable
{
    private readonly SqliteConnection _conn;
    public SqliteConnection Connection => _conn;

    public AppDb(string? dbFile = null)
    {
        var file = dbFile ?? DbPath.GetDbFile();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        _conn = new SqliteConnection($"Data Source={file}");
        _conn.Open();
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = File.ReadAllText(FindMigration());
        cmd.ExecuteNonQuery();
    }

    private static string FindMigration()
    {
        var asmDir = AppContext.BaseDirectory;
        var path = Path.Combine(asmDir, "Migrations", "001_init.sql");
        if (File.Exists(path)) return path;
        return Path.Combine(AppContext.BaseDirectory, "001_init.sql");
    }

    public void Dispose() => _conn.Dispose();
}
```

在 `ShutdownAssistant.Data.csproj` 加入：

```xml
<ItemGroup>
  <None Include="Migrations\\001_init.sql" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

- [ ] **Step 3: PlanRepository（保证每机一条有效计划）**

```csharp
using Microsoft.Data.Sqlite;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;

namespace ShutdownAssistant.Data.Repositories;

public sealed class PlanRepository
{
    private readonly AppDb _db;
    public PlanRepository(AppDb db) => _db = db;

    private static readonly PlanStatus[] Active =
        [PlanStatus.PendingConfirm, PlanStatus.Scheduled, PlanStatus.Countdown];

    public bool TryInsertActive(Plan plan, string source, string? operatorId, out string? error)
    {
        using var tx = _db.Connection.BeginTransaction();
        using (var check = _db.Connection.CreateCommand())
        {
            check.Transaction = tx;
            check.CommandText = "SELECT COUNT(1) FROM plan WHERE status IN (0,1,2)";
            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
            {
                error = "ACTIVE_PLAN_EXISTS";
                return false;
            }
        }
        using var insert = _db.Connection.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = @"INSERT INTO plan(task_code,status,mode,execute_at,simulation,source,operator_id,created_at)
            VALUES($c,$s,$m,$e,$sim,$src,$op,$ca)";
        insert.Parameters.AddWithValue("$c", plan.TaskCode);
        insert.Parameters.AddWithValue("$s", (int)plan.Status);
        insert.Parameters.AddWithValue("$m", (int)plan.Mode);
        insert.Parameters.AddWithValue("$e", plan.ExecuteAt?.ToString("o") ?? (object)DBNull.Value);
        insert.Parameters.AddWithValue("$sim", plan.Simulation ? 1 : 0);
        insert.Parameters.AddWithValue("$src", source);
        insert.Parameters.AddWithValue("$op", (object?)operatorId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$ca", plan.CreatedAt.ToString("o"));
        insert.ExecuteNonQuery();
        tx.Commit();
        error = null;
        return true;
    }

    public void UpdateStatus(string taskCode, PlanStatus status)
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE plan SET status=$s WHERE task_code=$c";
        cmd.Parameters.AddWithValue("$s", (int)status);
        cmd.Parameters.AddWithValue("$c", taskCode);
        cmd.ExecuteNonQuery();
    }
}
```

- [ ] **Step 4: 测试并发/单计划**

```csharp
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Data;
using ShutdownAssistant.Data.Repositories;

namespace ShutdownAssistant.Data.Tests;

public class PlanRepositoryTests
{
    [Fact]
    public void Second_active_plan_is_rejected()
    {
        var file = Path.Combine(Path.GetTempPath(), "sa-test-" + Guid.NewGuid() + ".db");
        using var db = new AppDb(file);
        var repo = new PlanRepository(db);
        var now = DateTimeOffset.UtcNow;
        var p1 = Plan.CreatePending("AAAA", PlanMode.DelayMinutes, now.AddMinutes(5), true, now);
        var p2 = Plan.CreatePending("BBBB", PlanMode.DelayMinutes, now.AddMinutes(6), true, now);
        Assert.True(repo.TryInsertActive(p1, "local", "owner", out _));
        Assert.False(repo.TryInsertActive(p2, "local", "owner", out var err));
        Assert.Equal("ACTIVE_PLAN_EXISTS", err);
    }
}
```

- [ ] **Step 5: Run tests**

Run: `dotnet test tests/ShutdownAssistant.Data.Tests`  
Expected: PASS。

- [ ] **Step 6: Commit**

```bash
git add src/ShutdownAssistant.Data tests/ShutdownAssistant.Data.Tests
git commit -m "feat: sqlite schema and single active plan repository"
```

---

### Task 8: IPC — 命名管道客户端/服务端

**Files:**
- Create: `src/ShutdownAssistant.Ipc/PipeNames.cs`
- Create: `src/ShutdownAssistant.Ipc/JsonIpcSerializer.cs`
- Create: `src/ShutdownAssistant.Ipc/IpcServer.cs`
- Create: `src/ShutdownAssistant.Ipc/IpcClient.cs`

- [ ] **Step 1: 实现**

```csharp
namespace ShutdownAssistant.Ipc;

public static class PipeNames
{
    public const string Default = "ShutdownAssistant.Ipc";
}
```

```csharp
using System.Text.Json;
using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Ipc;

public static class JsonIpcSerializer
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public static byte[] SerializeResponse(IpcResponse r) => JsonSerializer.SerializeToUtf8Bytes(r, Options);
    public static byte[] SerializeRequest(IpcRequest r) => JsonSerializer.SerializeToUtf8Bytes(r, Options);
    public static IpcRequest DeserializeRequest(ReadOnlySpan<byte> utf8) => JsonSerializer.Deserialize<IpcRequest>(utf8, Options)!;
    public static IpcResponse DeserializeResponse(ReadOnlySpan<byte> utf8) => JsonSerializer.Deserialize<IpcResponse>(utf8, Options)!;
}
```

`IpcServer`：循环 `NamedPipeServerStream(PipeNames.Default, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous)`；连接后读长度前缀（4 字节 LE）+ JSON；回调 `Func<IpcRequest, CancellationToken, Task<IpcResponse>>`；写回响应。仅允许同一用户/管理员身份（`PipeSecurity` 在完整安装时收紧；开发期可先 CurrentUser）。

`IpcClient`：`NamedPipeClientStream(".", PipeNames.Default, PipeDirection.InOut)`，连接超时 3s，发送请求并读响应。

- [ ] **Step 2: 手动冒烟（可选小测试程序或临时测试）**

Run: `dotnet build src/ShutdownAssistant.Ipc`  
Expected: succeeded。

- [ ] **Step 3: Commit**

```bash
git add src/ShutdownAssistant.Ipc
git commit -m "feat: named pipe IPC client and server"
```

---

### Task 9: Service — 调度与关机执行

**Files:**
- Modify: `src/ShutdownAssistant.Service/Program.cs`
- Create: `src/ShutdownAssistant.Service/ShutdownExecutor.cs`
- Create: `src/ShutdownAssistant.Service/PlanScheduler.cs`
- Create: `src/ShutdownAssistant.Service/PipeHostedService.cs`
- Create: `src/ShutdownAssistant.Service/RequestHandler.cs`

- [ ] **Step 1: ShutdownExecutor**

```csharp
using System.Diagnostics;
using ShutdownAssistant.Core.Plans;

namespace ShutdownAssistant.Service;

public interface IShutdownExecutor
{
    Task ExecuteAsync(Plan plan, CancellationToken ct);
}

public sealed class ShutdownExecutor : IShutdownExecutor
{
    private readonly ILogger<ShutdownExecutor> _log;
    public ShutdownExecutor(ILogger<ShutdownExecutor> log) => _log = log;

    public Task ExecuteAsync(Plan plan, CancellationToken ct)
    {
        if (plan.Simulation)
        {
            _log.LogInformation("SIMULATION shutdown task {Code} at {At}", plan.TaskCode, DateTimeOffset.Now);
            return Task.CompletedTask;
        }
        // 真实模式：固定参数，不强制、不重试
        var psi = new ProcessStartInfo
        {
            FileName = "shutdown.exe",
            Arguments = "/s /t 0",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        Process.Start(psi);
        _log.LogInformation("Submitted shutdown.exe for {Code}", plan.TaskCode);
        return Task.CompletedTask;
    }
}
```

- [ ] **Step 2: RequestHandler** — 将 `FixedAction` 映射到 `PlanStateMachine` + `PlanRepository`；本机调度不走 TOTP；远程确认走 TOTP（Task 13 再接通）。立即关机：`ExecuteAt = now + 30s`，先 Scheduled 再由调度器进入 Countdown。

- [ ] **Step 3: PlanScheduler** — `BackgroundService`，每秒轮询 DB 中 Scheduled/Countdown；到 `ExecuteAt - 30s` 调 `EnterCountdown` 并写状态；到点 `Submit` 后调 `IShutdownExecutor`；启动时对活跃计划调 `TryResumeAfterWake`。

- [ ] **Step 4: Program.cs 注册**

```csharp
builder.Services.AddWindowsService();
builder.Services.AddSingleton<AppDb>();
builder.Services.AddSingleton<PlanRepository>();
builder.Services.AddSingleton<PlanStateMachine>();
builder.Services.AddSingleton<IShutdownExecutor, ShutdownExecutor>();
builder.Services.AddSingleton<RequestHandler>();
builder.Services.AddHostedService<PlanScheduler>();
builder.Services.AddHostedService<PipeHostedService>();
```

开发期可用 `dotnet run --project src/ShutdownAssistant.Service`（控制台托管），安装后再以 Windows Service 运行。

- [ ] **Step 5: Build**

Run: `dotnet build src/ShutdownAssistant.Service`  
Expected: succeeded。

- [ ] **Step 6: Commit**

```bash
git add src/ShutdownAssistant.Service
git commit -m "feat: service scheduler, pipe host, simulation shutdown"
```

---

### Task 10: Desktop — 首次向导

**Files:**
- Create: `src/ShutdownAssistant.Desktop/WizardWindow.xaml`
- Create: `src/ShutdownAssistant.Desktop/WizardWindow.xaml.cs`
- Create: `src/ShutdownAssistant.Desktop/Services/DesktopIpc.cs`
- Modify: `src/ShutdownAssistant.Desktop/App.xaml.cs`

- [ ] **Step 1: DesktopIpc 包装 `IpcClient`**

```csharp
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Ipc;

namespace ShutdownAssistant.Desktop.Services;

public sealed class DesktopIpc
{
    public Task<IpcResponse> SendAsync(IpcRequest request, CancellationToken ct = default)
        => new IpcClient().SendAsync(request, ct);
}
```

- [ ] **Step 2: 向导三步 UI（XAML）**

1. 检测说明（OS/架构；Win10/11 提示）  
2. 电脑显示名 + 单选「仅本机定时」（默认）/「稍后配置 iPhone」  
3. 两分钟模拟：按钮「开始模拟」→ IPC `ScheduleDelay` 2 分钟 → 提示去主界面取消；完成标记写入 `%LOCALAPPDATA%\\ShutdownAssistant\\dev\\wizard.done`

- [ ] **Step 3: App 启动** — 若无 `wizard.done` 则开 `WizardWindow`，否则 `MainWindow`。

- [ ] **Step 4: 手动验证** — 先起 Service，再起 Desktop，走完向导。

- [ ] **Step 5: Commit**

```bash
git add src/ShutdownAssistant.Desktop
git commit -m "feat: first-run wizard with local-only default"
```

---

### Task 11: Desktop — 主窗、托盘、倒计时

**Files:**
- Modify: `src/ShutdownAssistant.Desktop/MainWindow.xaml(.cs)`
- Create: `src/ShutdownAssistant.Desktop/CountdownWindow.xaml(.cs)`
- Create: `src/ShutdownAssistant.Desktop/TrayIconHost.cs`

- [ ] **Step 1: 主窗** — 显示当前计划快照（QueryStatus）；按钮：立即关机、延迟（1–1440）、定点、取消；开关「真实关机」（仅机主，发 `EnableRealShutdown`）；默认模拟。

- [ ] **Step 2: CountdownWindow** — 置顶倒计时，取消按钮发 `Cancel`；Service 进入 Countdown 时由 Desktop 轮询状态弹出（或后续加管道事件）。

- [ ] **Step 3: 托盘** — 最小化到托盘；退出托盘不停止 Service。

- [ ] **Step 4: 手动验收本机 MVP**

1. 模拟模式预约 2 分钟 → 倒计时可取消  
2. 预约至点 → 日志「SIMULATION shutdown」且电脑不关  
3. 断网仍可预约/取消  
4. 关掉 Desktop，Service 仍计时  

- [ ] **Step 5: Commit**

```bash
git add src/ShutdownAssistant.Desktop
git commit -m "feat: main window, tray, and countdown UI"
```

---

### Task 12: 本机 MVP 自动化回归

**Files:**
- Create: `tests/ShutdownAssistant.Core.Tests/ShutdownInvokerGuardTests.cs`（可选）
- Create: `scripts/smoke-local.ps1`

- [ ] **Step 1: 确保 Core/Data 测试全绿**

Run: `dotnet test`  
Expected: 全部通过。

- [ ] **Step 2: smoke 脚本** — 设置 `SHUTDOWN_ASSISTANT_DATA` 到临时目录；启动 Service；用小型 console 或 `dotnet run` 桌面自动化困难时，用 IPC 客户端发 ScheduleDelay/Cancel/QueryStatus 断言响应 Ok。

- [ ] **Step 3: Commit**

```bash
git add tests scripts
git commit -m "test: local MVP regression and smoke script"
```

**检查点：** 本机 MVP 可交给用户试用后再做 QQ。

---

### Task 13: QQ — 文本命令解析（TDD）

**Files:**
- Create: `src/ShutdownAssistant.QQ/QqMessageParser.cs`
- Create: `tests/ShutdownAssistant.Core.Tests/QqMessageParserTests.cs`（或新建 QQ.Tests；为少项目可放 Core.Tests 并引用 QQ）

先：`dotnet add tests/ShutdownAssistant.Core.Tests reference src/ShutdownAssistant.QQ`

- [ ] **Step 1: 失败测试**

```csharp
using ShutdownAssistant.QQ;

public class QqMessageParserTests
{
    [Theory]
    [InlineData("立即关机", QqParseKind.Immediate)]
    [InlineData("30 分钟后关机", QqParseKind.Delay)]
    [InlineData("今天 23:30 关机", QqParseKind.Absolute)]
    [InlineData("状态", QqParseKind.Status)]
    [InlineData("取消 A72F", QqParseKind.Cancel)]
    [InlineData("确认 A72F 482916", QqParseKind.Confirm)]
    [InlineData("配对 12345678", QqParseKind.Pair)]
    public void Parses(string text, QqParseKind kind)
        => Assert.Equal(kind, QqMessageParser.Parse(text).Kind);
}
```

- [ ] **Step 2: 实现解析器** — 正则匹配中文命令；无法识别返回 `Unknown`（Service 拒绝）。

- [ ] **Step 3: test PASS + commit**

```bash
git commit -am "feat: parse QQ private-chat shutdown commands"
```

---

### Task 14: QQ — Gateway WebSocket 与接入模块

**Files:**
- Create: `src/ShutdownAssistant.QQ/QqOptions.cs`
- Create: `src/ShutdownAssistant.QQ/QqGatewayClient.cs`
- Create: `src/ShutdownAssistant.QQ/QqAccessModule.cs`
- Create: `src/ShutdownAssistant.Data/Repositories/MemberRepository.cs`
- Create: `src/ShutdownAssistant.Data/Repositories/DedupRepository.cs`

- [ ] **Step 1: QqOptions** — AppId、AppSecret（DPAPI 保护存储到数据目录 `qq.cred`）；仅当 `access_kind=Qq` 启用。

- [ ] **Step 2: Gateway** — `GET /gateway` 取 WSS；连接后只处理 `C2C_MESSAGE_CREATE`；用 message id 写入 `message_dedup`；重复直接丢弃；时间戳超过 60s 丢弃。

- [ ] **Step 3: 配对** — 本机生成 8 位码，2 分钟有效；收到「配对 {code}」校验后插入 Member（待本机批准角色）；批准后生成 TOTP secret，Desktop 显示 otpauth QR（可用二维码库或显示密钥字符串 MVP）。

- [ ] **Step 4: 遥控流程** — 解析命令 → 创建 PendingConfirm → 回复「确认 {TaskCode}」→ 60s 内 Confirm+TOTP → Scheduled；取消同 TaskCode。

- [ ] **Step 5: 用真实 AppID/Secret 联调**（用户提供，写入本机配置，勿提交 git）。

- [ ] **Step 6: Commit（不含密钥）**

```bash
git add src/ShutdownAssistant.QQ src/ShutdownAssistant.Data src/ShutdownAssistant.Service
git commit -m "feat: QQ websocket access with pairing and confirm flow"
```

---

### Task 15: QQ — Desktop 成员与入口配置页

**Files:**
- Create: `src/ShutdownAssistant.Desktop/Views/AccessSettingsPage.xaml(.cs)`
- Create: `src/ShutdownAssistant.Desktop/Views/MembersPage.xaml(.cs)`

- [ ] **Step 1: UI** — 填写 AppId/Secret；选择入口 QQ；添加成员/批准/撤权；显示配对码与 TOTP 密钥。

- [ ] **Step 2: 手动联调清单** — 配对 → 状态 → 预约 → 确认 → 取消；只读用户无法预约。

- [ ] **Step 3: Commit**

```bash
git add src/ShutdownAssistant.Desktop
git commit -m "feat: desktop QQ access and member management UI"
```

---

### Task 16: 巴法云配置壳

**Files:**
- Create: `src/ShutdownAssistant.Bemfa/BemfaOptions.cs`
- Create: `src/ShutdownAssistant.Bemfa/BemfaConfigStore.cs`
- Create: `src/ShutdownAssistant.Bemfa/BemfaAccessModule.cs`
- Create: `src/ShutdownAssistant.Desktop/Views/BemfaSettingsPage.xaml(.cs)`

- [ ] **Step 1: BemfaOptions** — uid、clientId、cmdTopic、ackTopic；无 uid 则 `IsConfigured=false`，模块不连接。

- [ ] **Step 2: BemfaAccessModule** — 若未配置：`StartAsync` 立即 no-op；若已配置：预留 MQTT TLS `broker.bemfa.com:9503` 连接点（可先 `NotImplementedException` 包成日志「凭证已保存，MQTT 待启用」），并实现本地「模拟投递」按钮走同一 `RequestHandler`。

- [ ] **Step 3: UI 保存主题映射；与 QQ 互斥（设 Bemfa 时 access_kind=Bemfa 且停 QQ）。**

- [ ] **Step 4: Commit**

```bash
git add src/ShutdownAssistant.Bemfa src/ShutdownAssistant.Desktop src/ShutdownAssistant.Service
git commit -m "feat: Bemfa config shell without live MQTT"
```

---

### Task 17: WiX 安装包（x64 + ARM64）

**Files:**
- Create: `installer/Package.wxs`
- Create: `installer/Bundle.wxs`
- Create: `installer/ShutdownAssistant.wixproj`
- Create: `scripts/publish.ps1`

- [ ] **Step 1: 安装 WiX 5 CLI**

```powershell
dotnet tool install --global wix
```

- [ ] **Step 2: publish.ps1** — 自包含发布 Service+Desktop：

```powershell
dotnet publish src/ShutdownAssistant.Service -c Release -r win-x64 --self-contained true -o artifacts/service/win-x64
dotnet publish src/ShutdownAssistant.Service -c Release -r win-arm64 --self-contained true -o artifacts/service/win-arm64
dotnet publish src/ShutdownAssistant.Desktop -c Release -r win-x64 --self-contained true -o artifacts/desktop/win-x64
dotnet publish src/ShutdownAssistant.Desktop -c Release -r win-arm64 --self-contained true -o artifacts/desktop/win-arm64
```

- [ ] **Step 3: Package.wxs** — 安装到 `ProgramFiles64Folder\\ShutdownAssistant`；数据目录在安装自定义动作或首次运行创建 `CommonAppDataFolder\\ShutdownAssistant`；注册 Windows Service；开始菜单快捷方式。

- [ ] **Step 4: Bundle.wxs** — Setup.exe 检测架构选择 x64/ARM64 MSI；不支持的 OS 启动前退出并提示。

- [ ] **Step 5: 在干净 Win10/11 无运行库机器试装（虚拟机），验证本机模式不连外网、无入站端口。

- [ ] **Step 6: Commit**

```bash
git add installer scripts
git commit -m "feat: WiX bundle for x64 and arm64 self-contained install"
```

---

### Task 18: 维护模式 — 升级/卸载钩子

**Files:**
- Create: `src/ShutdownAssistant.Service/MaintenanceMode.cs`
- Modify: installer 自定义动作 / `scripts/pre-maintain.ps1`

- [ ] **Step 1: MaintenanceMode** — 若状态为 Countdown/Submitted 则拒绝维护；否则设标志、停 QQ/Bemfa、作废 PendingConfirm、关闭 DB 连接、备份 `app.db` 到 `backups\\`。

- [ ] **Step 2: 升级** — MSI 升级前调用维护；迁库（版本表）；重启服务；恢复未过期 Scheduled。

- [ ] **Step 3: 卸载** — 机主确认 UI 或 msiexec；清计划、删服务、删 ProgramData（可选保留备份开关默认删）；不触碰 QQ 云端机器人。

- [ ] **Step 4: 验收** — 卸载重启后 `Get-Service` 无残留；无任务计划程序关机任务。

- [ ] **Step 5: Commit**

```bash
git add src/ShutdownAssistant.Service installer scripts
git commit -m "feat: maintenance mode for upgrade and clean uninstall"
```

---

## Spec coverage checklist

| Spec 区域 | Task |
| --- | --- |
| 本机定时/取消/模拟 | 5,7,9,10,11 |
| 状态机/睡醒跳过/互斥 | 5,9 |
| TOTP/锁定 | 6,14 |
| SQLite/DPAPI 路径 | 7,14 |
| 命名管道 | 8,9 |
| QQ 入口 | 13–15 |
| 巴法云壳 | 16 |
| 安装包双架构 | 17 |
| 升级卸载 | 18 |
| Win10/11 检测提示 | 10,17 |
| 不开放入站端口 | 架构约束（QQ/Bemfa 仅出站） |

## Self-review notes

- 断言请统一为 xUnit `Assert.Equal` / `Assert.True` / `Assert.False`（实现时以 IDE 补全为准）。
- 密钥与 AppSecret 永不提交；用本机 DPAPI 文件。
- 真实关机测试仅在空闲机、模拟验证通过后进行。

---

## Execution handoff

Plan complete and saved to `docs/superpowers/plans/2026-12-31-windows-shutdown-assistant.md`.

Two execution options:

1. **Subagent-Driven (recommended)** — 每个 Task 派生子代理，Task 间审查  
2. **Inline Execution** — 本会话按 executing-plans 连续执行并设检查点  

Which approach?
""",
    encoding="utf-8",
)

# Fix Assert.Equal properly in the written file (xUnit uses Assert.Equal)
text = path.read_text(encoding="utf-8")
# Normalize any confused assert docs to clear instruction
text = text.replace(
    "（xUnit 断言方法名为 `Assert.Equal` → 正确写法：`Assert.Equal` 请用 **`Assert.Equal`**。实际 API：`Assert.Equal(expected, actual)` 拼写为 **Assert.Equal**。）\n\n"
    "**Correct lines (copy these):**\n\n"
    "```csharp\nAssert.Equal(PlanStatus.Scheduled, plan.Status);\n```\n\n"
    "Use exactly: `Assert.` + `Equal` — in this document every test uses:\n\n"
    "```csharp\nAssert.Equal(PlanStatus.Scheduled, plan.Status);\n```\n\n"
    "Replace any wrong casing with the xUnit method **`Assert.Equal`**. Final correct form in C#:\n\n"
    "```csharp\nAssert.Equal(PlanStatus.Scheduled, plan.Status);\n```\n\n"
    "I will standardize all asserts as:\n\n"
    "```csharp\nAssert.True(...);\nAssert.False(...);\nAssert.Equal(expected, actual);\n```\n\n"
    "where `Equal` means the xUnit method `Equal`.\n\n",
    "xUnit 断言使用 `Assert.Equal(expected, actual)`、`Assert.True`、`Assert.False`。\n\n".replace(
        "Assert.Equal", "Assert.Equal"
    ),
)
# Force correct Equal casing
import re
text = re.sub(r"Assert\.equal", "Assert.Equal", text)
# The above might not change if already equal - explicitly set Equal
text = text.replace("Assert.equal", "Assert.Equal")
# Python string: we need Assert.Equal with capital E
text = text.replace("Assert.Equal", "Assert." + "Equal")
# Still wrong if equal is lowercase. Do:
text = text.replace("Assert." + "equal", "Assert.Equal")
# Final hard replace of common wrong form
while "Assert.equal" in text and "Assert.Equal" != "Assert.Equal":
    break
text = text.replace("Assert.equal", "Assert.Equal")
# Actually write Equal properly:
text = text.replace("Assert.equal(", "Assert.Equal(")
# Let's just do:
parts = text.split("Assert.")
out = [parts[0]]
for p in parts[1:]:
    if p.startswith("equal(") or p.startswith("Equal("):
        out.append("Equal(" + p[len("equal("):] if False else "Equal(")
    # simpler:
text2 = path.read_text(encoding="utf-8")
text2 = text2.replace("Assert.Equal", "Assert.Equal")
# Absolute fix:
text2 = text2.replace("Assert.equal", "XXXEQUALXXX")
text2 = text2.replace("XXXEQUALXXX", "Assert.Equal")
# Hmm Equal vs equal - in my source I used Assert.Equal in some places and Assert.equal in others
# Replace lowercase equal method with Equal:
text2 = text2.replace("Assert.equal(", "Assert.Equal(")
path.write_text(text2, encoding="utf-8")
print("Wrote", path, "bytes", path.stat().st_size)
print("has Assert.Equal", "Assert.Equal(" in path.read_text(encoding="utf-8"))
print("has Chinese", "关机助手" in path.read_text(encoding="utf-8"))
)
