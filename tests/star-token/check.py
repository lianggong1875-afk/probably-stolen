"""Exercise the production Star scheduling and reward methods with in-memory game fixtures."""
from pathlib import Path
import os
import subprocess
import tempfile

repo = Path(__file__).resolve().parents[2]
source = (repo / "src" / "Star.cs").read_text(encoding="utf-8-sig")


def block(declaration):
    start = source.index(declaration)
    brace = source.index("{", start)
    depth, end = 1, brace + 1
    while depth:
        depth += (source[end] == "{") - (source[end] == "}")
        end += 1
    return source[start:end]


support = """
using System;
using System.Collections.Generic;
namespace DeepSpacePawn {
class StoreClient { public Action OnArrival, OnDismiss; }
class StoreClientManager {
    public readonly List<StoreClient> Clients = new();
    public void AddClient(StoreClient client) => Clients.Add(client);
}
static class StoreClientListDict { public static StoreClient CreateStoreClient(string id) => new(); }
class PlayerStore { public Dictionary<string, int> wantedStatus = new(); }
class GameItem { }
static class DspHost {
    public static PlayerStore Store = new();
    public static GameItem TrySpawnItem(string id) => new();
}
static class RNG { public static bool Roll(int percent) => false; }
static class DspLog {
    public static void Info(string message) {}
    public static void Warn(string message) {}
    public static void Error(string message, Exception error) => throw new Exception(message, error);
}
static class DspState {
    public static Dictionary<string, int> Values = new();
    public static HashSet<string> Flags = new();
    public static int GetValue(string key, string name, int fallback) => Values.GetValueOrDefault(name, fallback);
    public static void SetValue(string key, string name, int value) => Values[name] = value;
    public static bool Has(string key, string flag) => Flags.Contains(flag);
    public static void Set(string key, string flag) => Flags.Add(flag);
}
static class DspStock {
    public static bool Room;
    public static int Attempts, Placed;
    public static bool Place(GameItem token, string label, bool owned) {
        if (token == null || !owned) throw new InvalidOperationException("wrong item ownership");
        Attempts++;
        if (Room) Placed++;
        return Room;
    }
}
static class Star {
    const int MinDay=2, DayModSunday=1, DayModWednesday=4, StoryGapDays=7;
    const string StateKey=StarDef.StateKey, KeyAct="act", KeyActDay="act_day", KeyLastVisitDay="last_day";
    const string FlagToldOdin="told_odin", FlagReported="reported", FlagTokenGiven="token_given", WantedPosterId="wanted_star";
    const string IdRevToken="star_rev_token", BuyClientId="star_buy", SellClientId="star_sell";
    static int ActDone => DspState.GetValue(StateKey, KeyAct, 0);
    static void TryShowcaseRevTrader(StoreClientManager manager, int day) {}
    static bool IsAnyQueued(StoreClientManager manager) => false;
    static string StoryClientIdFor(int act) => "story-" + act;
    internal static void GiveFinal() => REAL_GRANT;
"""
fixture = """
}
static class Entry {
    static int count;
    static void Need(bool ok, string message) { if (!ok) throw new Exception(message); count++; }
    static StoreClient Visit(int day) {
        var manager = new StoreClientManager();
        Need(Star.TryScheduledVisit(manager, day) && manager.Clients.Count == 1, "one Star visit should be queued");
        return manager.Clients[0];
    }
    static void Reset(int act) {
        DspState.Values.Clear(); DspState.Flags.Clear(); DspState.Values["act"] = act;
        DspHost.Store.wantedStatus.Clear(); DspStock.Attempts = 0; DspStock.Placed = 0; DspStock.Room = false;
    }
    static void Main() {
        Reset(3);
        var finale = Visit(8);
        Star.GiveFinal(); finale.OnDismiss();
        Need(DspState.Values["act"] == 4, "full storage must not prevent completing act four");
        Need(!DspState.Flags.Contains("token_given") && DspStock.Attempts == 2, "failed placement must stay pending");
        var tooFull = Visit(11);
        Need(DspStock.Attempts == 2, "scheduling must not transfer the item");
        tooFull.OnArrival?.Invoke();
        Need(DspStock.Attempts == 3 && !DspState.Flags.Contains("token_given"), "full arrival should retry without consuming reward");
        DspStock.Room = true;
        var ready = Visit(15);
        Need(DspStock.Placed == 0, "transfer must wait for a real arrival");
        ready.OnArrival?.Invoke();
        Need(DspStock.Placed == 1 && DspState.Flags.Contains("token_given"), "later arrival must recover pending reward");
        ready.OnArrival?.Invoke(); Visit(18).OnArrival?.Invoke();
        Need(DspStock.Attempts == 4 && DspStock.Placed == 1, "successful reward was repeated");
        foreach (string disqualifier in new[] {"told_odin", "reported", "captured"}) {
            Reset(4); DspStock.Room = true;
            var customer = Visit(8);
            if (disqualifier == "captured") DspHost.Store.wantedStatus["wanted_star"] = 1;
            else DspState.Flags.Add(disqualifier);
            customer.OnArrival?.Invoke();
            Need(DspStock.Attempts == 0, "reward issued despite " + disqualifier);
        }
        Console.WriteLine("Star token recovery: " + count + " assertions, 0 failed");
    }
}}
"""

methods = [
    "internal static bool TryScheduledVisit(",
    "private static bool TryQueueStory(",
    "private static bool IsReportedOrCaptured(",
    "private static bool ToldOrReported(",
    "private static void GrantToken(",
]
grant = "GrantToken(onFinalVisit: true)" if "GrantToken(bool onFinalVisit)" in source else "GrantToken()"

with tempfile.TemporaryDirectory(prefix="freya-star-test-") as temp:
    folder = Path(temp)
    (folder / "Test.csproj").write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
        "<TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>", encoding="utf-8")
    (folder / "NuGet.Config").write_text(
        "<configuration><packageSources><clear /></packageSources></configuration>", encoding="utf-8")
    (folder / "FreyaCharacter.cs").write_bytes((repo / "src" / "FreyaCharacter.cs").read_bytes())
    (folder / "Program.cs").write_text(
        support.replace("REAL_GRANT", grant) + "\n".join(map(block, methods)) + fixture, encoding="utf-8")
    env = dict(os.environ, DOTNET_CLI_HOME=str(folder), NUGET_PACKAGES=str(folder / "packages"),
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", DOTNET_GENERATE_ASPNET_CERTIFICATE="false")
    subprocess.run([os.environ.get("DOTNET", "dotnet"), "run", "--project", str(folder / "Test.csproj")],
                   cwd=folder, env=env, check=True)
