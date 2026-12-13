# Build temporary consumers under the repository so the real MSBuild imports apply.
param([string]$MSBuildPath)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$parent = [IO.Path]::GetFullPath((Join-Path $root 'obj/rule-checks'))
$probe = Join-Path $parent ([Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Force -Path $probe)

function Invoke-Probe([bool]$testProject, [string[]]$expected) {
    $project = Join-Path $probe 'Probe.csproj'
    if ($MSBuildPath) {
        $output = & $MSBuildPath $project -restore -nologo -p:Configuration=Release "-p:ProbeIsTest=$testProject" 2>&1
    } else {
        $output = & dotnet build $project -c Release --nologo "-p:ProbeIsTest=$testProject" 2>&1
    }
    $code = $LASTEXITCODE
    $log = $output -join [Environment]::NewLine
    if ($expected.Length -eq 0) {
        if ($code -ne 0) { throw "Expected a successful build.$([Environment]::NewLine)$log" }
        Write-Output 'PASS  Probe compiled without errors.'
        return
    }

    if ($code -eq 0) { throw 'Expected analyzer errors, but the build succeeded.' }
    foreach ($diagnostic in $expected) {
        if ($log -notmatch [regex]::Escape($diagnostic)) { throw "Missing $diagnostic in build output.$([Environment]::NewLine)$log" }
        Write-Output "PASS  Compiler reported $diagnostic"
    }
}

try {
    Set-Content -LiteralPath (Join-Path $probe 'Probe.csproj') -Value @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><IsTestProject>$(ProbeIsTest)</IsTestProject></PropertyGroup>
  <ItemGroup><PackageReference Include="Microsoft.Extensions.Hosting" /></ItemGroup>
</Project>
'@
    $source = Join-Path $probe 'Probe.cs'
    Set-Content -LiteralPath $source -Value @'
internal sealed class Undocumented
{
    private sealed class Nested { }
    public void Execute() { }
}
'@
    Invoke-Probe $false @("SAG001", "'Undocumented'", "'Nested'", "'Execute'")
    Invoke-Probe $true @()

    Set-Content -LiteralPath $source -Value @'
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>Exercises the shared compile-time rules.</summary>
internal sealed class Probe
{
    private const int One = 1;

    /// <summary>Combines the supplied values.</summary>
    public int BadDocs(int number) => number + 42;

    /// <summary>Reads environment-specific data.</summary>
    public string? Read(IConfiguration raw) => raw["key"];

    /// <summary>Starts logging.</summary>
    public void Start(ILogger? logger = null) => (logger ?? NullLogger.Instance).LogInformation("Started");

    /// <summary>Misplaced opening tag.
    /// </summary>
    public void Layout() { }
}
'@
    Invoke-Probe $false @('SAG002', 'SAG003', 'SAG004', 'SAG005', 'SAG006', 'SAG007')

    Set-Content -LiteralPath $source -Value @'
/// <summary>Exercises field naming.</summary>
internal sealed class FieldNames
{
    internal int Value => WrongName + OK_CONSTANT;
    private static readonly int WrongName = 1;
    private const int OK_CONSTANT = 1;
}
'@
    Invoke-Probe $false @('IDE1006')
    $names = Get-Content -LiteralPath $source -Raw
    Set-Content -LiteralPath $source -Value ($names.Replace('WrongName', '_value').Replace('OK_CONSTANT', 'WrongConstant'))
    Invoke-Probe $false @('IDE1006')

    Set-Content -LiteralPath $source -Value @'
using Microsoft.Extensions.Logging;

/// <summary>Checks forwarding a logger to another constructor.</summary>
internal sealed class Worker
{
    internal Worker(ILogger logger) : this(logger, true) { }
    private Worker(ILogger dependency, bool enabled) => ArgumentNullException.ThrowIfNull(dependency);
}
'@
    $guarded = Get-Content -LiteralPath $source -Raw
    Invoke-Probe $false @()
    Set-Content -LiteralPath $source -Value ($guarded.Replace('ILogger dependency', 'object dependency').Replace(
        '=> ArgumentNullException.ThrowIfNull(dependency);', '{ }'))
    Invoke-Probe $false @('SAG005')

    Set-Content -LiteralPath $source -Value @'
using Microsoft.Extensions.DependencyInjection;

/// <summary>Exercises configuration and limits inside expressions.</summary>
internal sealed class Limits
{
    internal bool Accept(int size)
    {
        var fits = size < 4096;
        return fits;
    }

    internal void Register(IServiceCollection services) =>
        services.AddOptions<Limits>().BindConfiguration(SECTION);

    /// <inheritdoc cref="object.ToString"/>
    public void Unrelated() { }

    private const string SECTION = "Limits";
}
'@
    Invoke-Probe $false @('SAG001', 'SAG004', 'SAG007')

    Set-Content -LiteralPath $source -Value @'
using Microsoft.Extensions.Logging;

internal sealed class TestWorker
{
    private readonly ILogger _log;

    internal TestWorker(ILogger logger)
    {
        _log = logger;
        ArgumentNullException.ThrowIfNull(logger);
    }
}
'@
    Invoke-Probe $true @('SAG005', 'SAG006')

    Set-Content -LiteralPath $source -Value @'
/// <summary>Checks a limit.</summary>
internal sealed class Budget
{
    internal bool Allows(int count) => count is <= 123;
}
'@
    Invoke-Probe $false @('SAG007')

    Set-Content -LiteralPath $source -Value @'
using Microsoft.Extensions.DependencyInjection;

/// <summary>Checks an inline section name even when binding through an extension method.</summary>
internal sealed class Binding
{
    internal void Register(IServiceCollection services) =>
        services.AddOptions<Binding>().BindConfiguration("Binding");
}
'@
    Invoke-Probe $false @('SAG004', 'SAG007')

    # End on a positive control so callers also receive a successful native exit code.
    Set-Content -LiteralPath $source -Value @'
/// <summary>Checks an inherited contract and a named comparison limit.</summary>
internal sealed class Limits
{
    /// <inheritdoc />
    public override string ToString() => nameof(Limits);

    internal bool Accept(int size)
    {
        var fits = size < MAX_SIZE;
        return fits;
    }

    private const int MAX_SIZE = 4096;
}
'@
    Invoke-Probe $false @()
}
finally {
    $resolved = (Resolve-Path -LiteralPath $probe).Path
    if ([IO.Path]::GetDirectoryName($resolved) -ne $parent) { throw 'Unexpected probe directory.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
