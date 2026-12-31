// SPDX-License-Identifier: AGPL-3.0-or-later

#nullable enable
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Content.Pirate.Server.GameTicking.Rules.Components;
using Content.Server.GameTicking;
using Content.Server.Ghost;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Mind;
using Content.Server.Preferences.Managers;
using Content.Server.Roles;
using Content.Server.Station.Systems;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Roles.Jobs;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Pirate.Sim;

[TestFixture]
public sealed class DynamicModeLiveSim
{
    private static readonly string[] SecurityJobs =
        ["SecurityOfficer", "Warden", "SecurityOfficer", "Detective", "SecurityOfficer", "WardenHelper", "SecurityOfficer"];
    private static readonly string[] MedicalJobs = ["MedicalDoctor", "Chemist", "Paramedic", "MedicalDoctor", "MedicalDoctor"];
    private static readonly string[] CommandJobs = ["Captain", "ResearchDirector", "ChiefEngineer", "HeadOfPersonnel"];
    private static readonly string[] CrewJobs =
    [
        "StationAi", "StationEngineer", "Scientist", "CargoTechnician", "Passenger", "Botanist", "Chef", "Janitor",
        "StationEngineer", "Scientist", "Chaplain", "Clown", "Passenger", "SalvageSpecialist", "Bartender",
        "AtmosphericTechnician", "Passenger", "Borg", "Mime", "Librarian", "Musician", "Passenger", "Scientist",
        "TechnicalAssistant", "Passenger", "ServiceWorker", "Passenger", "Passenger",
    ];

    private static int Env(string name, int fallback)
        => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : fallback;

    [Test]
    public async Task Run()
    {
        var preset = Environment.GetEnvironmentVariable("SIM_PRESET");
        if (string.IsNullOrEmpty(preset))
            Assert.Ignore("SIM_PRESET is not set.");

        var ready = Env("SIM_READY", 23);
        var security = Env("SIM_SEC", 3);
        var medical = Env("SIM_MED", 2);
        var command = Env("SIM_CMD", 2);
        var observers = Env("SIM_OBS", 3);
        var late = Env("SIM_LATE", 4);
        var rounds = Env("SIM_ROUNDS", 1);
        var minutes = Env("SIM_MINUTES", 0);
        var tps = Env("SIM_TPS", 10);
        var budgetMinutes = Env("SIM_WALL", 150);
        var output = Environment.GetEnvironmentVariable("SIM_OUT") ?? "sim.jsonl";

        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, DummyTicker = false });
        var server = pair.Server;
        pair.ServerLogHandler.FailureLevel = null;
        pair.ClientLogHandler.FailureLevel = null;

        var ticker = server.System<GameTicker>();
        var minds = server.System<MindSystem>();
        var roles = server.System<RoleSystem>();
        var jobs = server.System<SharedJobSystem>();
        var mobs = server.System<MobStateSystem>();
        var ghosts = server.System<GhostSystem>();
        var ghostRoles = server.System<GhostRoleSystem>();
        var stations = server.System<StationSystem>();
        var prefs = server.ResolveDependency<IServerPreferencesManager>();
        var entMan = server.EntMan;
        var random = new Random();

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCVars.GameLobbyEnabled, true);
            server.CfgMan.SetCVar(CCVars.EmergencyShuttleAutoCallTime, 1000);
            // Dummy clients cannot receive a vote, so the cult never elects its steward.
            server.CfgMan.SetCVar(Content.Shared._DV.CCVars.DCCVars.CosmicCultStewardVoteDelayTimer, 1_000_000);
            server.CfgMan.SetCVar(CCVars.GameMap, "SalternTP");
            server.CfgMan.SetCVar(CVars.NetTickrate, tps);
        });
        await server.WaitPost(() => ticker.RestartRound());
        await server.WaitRunTicks(10);

        var players = (await server.AddDummySessions(ready)).ToList();
        var watchers = (await server.AddDummySessions(observers)).ToList();
        var latecomers = (await server.AddDummySessions(late)).ToList();
        await server.WaitRunTicks(10);
        for (var i = 0; i < 200 && !players.Concat(watchers).Concat(latecomers).All(prefs.HavePreferencesLoaded); i++)
            await server.WaitRunTicks(5);
        Assert.That(players.Concat(watchers).Concat(latecomers).All(prefs.HavePreferencesLoaded), "Preferences never loaded.");

        var antagIds = server.ProtoMan.EnumeratePrototypes<AntagPrototype>()
            .Where(a => a.SetPreference)
            .Select(a => new ProtoId<AntagPrototype>(a.ID))
            .ToArray();

        var wall = Stopwatch.StartNew();
        for (var round = 0; round < rounds && wall.Elapsed.TotalMinutes < budgetMinutes; round++)
        {
            await server.WaitPost(() =>
            {
                ticker.RestartRound();
                ticker.SetGamePreset(preset!);
            });
            await server.WaitRunTicks(10);
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PreRoundLobby));

            await server.WaitPost(() =>
            {
                var assigned = new List<string>();
                assigned.AddRange(SecurityJobs.Take(security));
                assigned.AddRange(MedicalJobs.Take(medical));
                assigned.AddRange(CommandJobs.Take(command));
                assigned.AddRange(CrewJobs.Take(ready - assigned.Count));
                for (var i = 0; i < players.Count; i++)
                    SetProfile(players[i], assigned[i]);
                foreach (var session in latecomers)
                    SetProfile(session, "Passenger");
                foreach (var session in watchers)
                    SetProfile(session, "Passenger");

                foreach (var session in players)
                    ticker.ToggleReady(session, true);
                Assert.That(ticker.PlayerGameStatuses.Values.Count(s => s == PlayerGameStatus.ReadyToPlay), Is.EqualTo(ready));
                ticker.StartRound(true);
            });
            await server.WaitRunTicks(5);
            await server.WaitPost(() =>
            {
                foreach (var session in watchers)
                    ticker.JoinAsObserver(session);
            });
            await server.WaitRunTicks(tps * 5);

            var snapshots = new List<object>();
            await server.WaitPost(() => snapshots.Add(Snapshot(0)));

            var joined = 0;
            var ended = -1;
            var takeovers = new List<string>();
            var clock = Stopwatch.StartNew();
            for (var minute = 1; minute <= minutes; minute++)
            {
                await server.WaitRunTicks(tps * 60);
                if (ticker.RunLevel != GameRunLevel.InRound)
                {
                    ended = minute;
                    break;
                }

                var now = minute;
                await server.WaitPost(() =>
                {
                    if (now is 5 or 12 or 20 or 35 && joined < latecomers.Count && stations.GetStations().FirstOrDefault() is { Valid: true } station)
                        ticker.MakeJoinGame(latecomers[joined++], station);

                    foreach (var session in players.Concat(latecomers))
                    {
                        if (session.AttachedEntity is { } body && mobs.IsDead(body) && minds.TryGetMind(session, out var mind, out _))
                            ghosts.OnGhostAttempt(mind, true);
                    }

                    foreach (var role in ghostRoles.GhostRoles.ToArray())
                    {
                        var ghost = watchers.Concat(players).Concat(latecomers)
                            .FirstOrDefault(s => entMan.HasComponent<GhostComponent>(s.AttachedEntity));
                        if (ghost == null)
                            break;

                        // Only hostile roles matter here; harmless mice would use up the few observers.
                        var name = entMan.ToPrettyString(role.Owner).Prototype ?? "?";
                        if (!IsHostile(name) || !ghostRoles.Takeover(ghost, role.Comp.Identifier))
                            continue;

                        if (!takeovers.Exists(t => t.EndsWith(":SpawnPointGhostParadoxClone")) || name != "SpawnPointGhostParadoxClone")
                            takeovers.Add($"{now}:{name}");
                    }

                    if (now % 15 == 0 || now == minutes)
                        snapshots.Add(Snapshot(now));
                });
            }

            object? line = null;
            await server.WaitPost(() =>
            {
                line = new
                {
                    preset, ready, security, medical, command, observers, late, round, minutes, ended,
                    wall = clock.Elapsed.TotalSeconds,
                    dynamic = DynamicState(),
                    rules = ticker.AllPreviousGameRules.Select(r => $"{r.Item1.TotalMinutes:0.0}|{r.Item2}").ToArray(),
                    takeovers,
                    snapshots,
                };
            });
            await File.AppendAllTextAsync(output, "SIM|" + JsonSerializer.Serialize(line) + "\n");
        }

        return;

        bool IsHostile(string id)
            => id.StartsWith("SpawnPoint") || id.Contains("Antag") || id.Contains("GhostRole") || id.Contains("Spawner");

        void SetProfile(ICommonSession session, string job)
        {
            var profile = (HumanoidCharacterProfile) prefs.GetPreferences(session.UserId).Characters[0];
            profile = profile
                .WithJobPriorities([new KeyValuePair<ProtoId<JobPrototype>, JobPriority>(job, JobPriority.High)])
                .WithPreferenceUnavailable(PreferenceUnavailableMode.SpawnAsOverflow)
                .WithAntagPreferences(antagIds.Where(_ => random.NextDouble() < 0.7).ToArray());
            prefs.SetProfile(session.UserId, 0, profile).Wait();
        }

        object? DynamicState()
        {
            var query = entMan.AllEntityQueryEnumerator<DynamicModeComponent>();
            if (!query.MoveNext(out _, out var mode))
                return null;

            var drafted = new List<string>();
            foreach (var (_, entry) in mode.Drafted)
                drafted.Add(entry.Rule.Id);
            var threats = new List<string>();
            foreach (var threat in mode.UsedThreats)
                threats.Add(threat.Id);
            return new { budget = mode.Budget, team = mode.TeamRule != null, heavy = mode.HeavyRule != null, later = mode.DraftLater, drafted, threats };
        }

        object Snapshot(int minute)
        {
            var antags = new List<object>();
            var query = entMan.AllEntityQueryEnumerator<MindComponent>();
            while (query.MoveNext(out var uid, out var mind))
            {
                if (!roles.MindIsAntagonist(uid))
                    continue;

                var kinds = new List<string>();
                foreach (var role in mind.MindRoleContainer.ContainedEntities)
                {
                    if (entMan.TryGetComponent<MindRoleComponent>(role, out var comp) && comp.AntagPrototype is { } antag)
                        kinds.Add(antag.Id);
                }

                jobs.MindTryGetJobId(uid, out var job);
                var alive = mind.OwnedEntity is { } body && mobs.IsAlive(body);
                antags.Add(new { kinds, job = job?.Id, alive });
            }

            var living = players.Concat(latecomers).Count(s => s.AttachedEntity is { } body && mobs.IsAlive(body));
            var ghostCount = players.Concat(latecomers).Concat(watchers).Count(s => entMan.HasComponent<GhostComponent>(s.AttachedEntity));
            return new { minute, living, ghosts = ghostCount, antags };
        }
    }
}
