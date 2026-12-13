"""Compile the production placement registry and check owner cleanup/retry with host fixtures."""
from pathlib import Path
import os
import subprocess
import tempfile

repo = Path(__file__).resolve().parents[2]
fixture = """
using System;
using System.Collections.Generic;
using System.Linq;
namespace DeepSpacePawn {
class GameItem { public Shape modifiedShape = new(); }
class Shape { public int width = 2, height = 1; }
static class DirectoryMaster {
    public static bool Ready;
    public static bool Has<T>(string key) => Ready;
    public static GameItem Item(string key, bool playerOwns) => Ready ? new() : null;
}
static class FreyaWeapons { public const string IdVerdict = "verdict", IdReplica = "replica"; }
static class DspCore { public const string ModId = "freya"; }
static class DspLog {
    public static void Info(string message) {}
    public static void Warn(string message) {}
    public static void Error(string message, Exception error) => throw new Exception(message, error);
}
static class ModHelper {
    public static int ThrowOnCall = -1, Calls;
    public static HashSet<(string owner, string gun, string mod)> Rows = new();
    public static void AddGunModPlacement(string owner, string gun, string mod, string sprite, int x, int y,
        int shiftX, int shiftY, bool flip, int w, int h, int cellsX, int cellsY) {
        if (++Calls == ThrowOnCall) throw new InvalidOperationException("fixture registration interrupted");
        Rows.Add((owner, gun, mod));
    }
    public static void RemoveGunModPlacements(string owner) => Rows.RemoveWhere(row => row.owner == owner);
}
static class Entry {
    static int assertions;
    static int Own => ModHelper.Rows.Count(row => row.owner == DspCore.ModId);
    static void Need(bool yes, string message) { if (!yes) throw new Exception(message); assertions++; }
    static void Main() {
        ModHelper.Rows.Add(("other", "verdict", "shared_attachment"));
        FreyaGunModPlacements.Register();
        Need(Own == 12, "partial register must retain 12 rows with known shapes");
        FreyaGunModPlacements.Unregister();
        Need(Own == 0 && ModHelper.Rows.Count == 1, "partial teardown must release only its own rows");
        DirectoryMaster.Ready = true;
        ModHelper.ThrowOnCall = ModHelper.Calls + 3;
        try { FreyaGunModPlacements.Register(); throw new Exception("expected registration interruption"); }
        catch (InvalidOperationException e) when (e.Message == "fixture registration interrupted") {}
        Need(Own == 2, "fixture should stop after two rows");
        FreyaGunModPlacements.Register();
        Need(Own == 22, "interrupted register did not retry");
        int calls = ModHelper.Calls;
        FreyaGunModPlacements.Register();
        Need(ModHelper.Calls == calls && Own == 22, "complete registration was repeated");
        FreyaGunModPlacements.Unregister();
        FreyaGunModPlacements.Unregister();
        Need(Own == 0 && ModHelper.Rows.Count == 1, "repeated teardown must not touch another owner");
        Console.WriteLine("Placement lifecycle: " + assertions + " assertions, 0 failed");
    }
}}
"""
with tempfile.TemporaryDirectory(prefix="freya-placement-test-") as temp:
    folder = Path(temp)
    (folder / "Test.csproj").write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
        "<TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>", encoding="utf-8")
    (folder / "NuGet.Config").write_text(
        "<configuration><packageSources><clear /></packageSources></configuration>", encoding="utf-8")
    (folder / "FreyaGunModPlacements.cs").write_bytes((repo / "src" / "FreyaGunModPlacements.cs").read_bytes())
    (folder / "Program.cs").write_text(fixture, encoding="utf-8")
    env = dict(os.environ, DOTNET_CLI_HOME=str(folder), NUGET_PACKAGES=str(folder / "packages"),
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", DOTNET_GENERATE_ASPNET_CERTIFICATE="false")
    subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", str(folder / "Test.csproj")],
                   cwd=folder, env=env, check=True)
