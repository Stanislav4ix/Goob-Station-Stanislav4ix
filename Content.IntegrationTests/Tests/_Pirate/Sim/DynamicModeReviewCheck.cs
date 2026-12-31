// SPDX-License-Identifier: AGPL-3.0-or-later

#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Pirate.Server.GameTicking.Rules.Components;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Server.Preferences.Managers;
using Content.Server.Roles;
using Content.Server.Traitor.Uplink;
using Content.Shared._Pirate.Reputation;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mindshield.Components;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Pirate.Sim;

[TestFixture, NonParallelizable]
public sealed class DynamicModeReviewCheck
{
    private static string Info = "";
    private static List<DynamicAntagEntry>? AllAntags;
    private static List<DynamicTeamEntry>? AllTeams;

    private sealed record Plan(string[] Jobs, string[] Antags);

    private static void Set(object target, string field, object value) => target.GetType().GetField(field)!.SetValue(target, value);

    private static async Task Play(Action<DynamicModeComponent> tune, Func<int, Plan> plan, int ready, int tps, Func<Ctx, Task> check)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, DummyTicker = false });
        var server = pair.Server;
        pair.ServerLogHandler.FailureLevel = null;
        pair.ClientLogHandler.FailureLevel = null;
        var ticker = server.System<GameTicker>();
        var prefs = server.ResolveDependency<IServerPreferencesManager>();
        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCVars.GameLobbyEnabled, true);
            server.CfgMan.SetCVar(CCVars.EmergencyShuttleAutoCallTime, 1000);
            server.CfgMan.SetCVar(CCVars.GameMap, "SalternTP");
            server.CfgMan.SetCVar(CVars.NetTickrate, tps);
            Assert.That(server.ProtoMan.Index<EntityPrototype>("DynamicMode")
                .TryComp<DynamicModeComponent>(out var mode, server.EntMan.ComponentFactory));
            AllAntags ??= mode!.Antags;
            AllTeams ??= mode!.Teams;
            Set(mode!, "Antags", AllAntags);
            Set(mode!, "Teams", AllTeams);
            tune(mode!);
            ticker.RestartRound();
            ticker.SetGamePreset("DynamicMode");
        });
        await server.WaitRunTicks(10);
        var players = (await server.AddDummySessions(ready)).ToList();
        for (var i = 0; i < 200 && !players.All(prefs.HavePreferencesLoaded); i++)
            await server.WaitRunTicks(5);

        await server.WaitPost(() =>
        {
            ticker.RestartRound();
            ticker.SetGamePreset("DynamicMode");
        });
        await server.WaitRunTicks(10);

        await server.WaitPost(() =>
        {
            for (var i = 0; i < players.Count; i++)
            {
                var (jobs, antags) = plan(i);
                var profile = (HumanoidCharacterProfile) prefs.GetPreferences(players[i].UserId).Characters[0];
                var priorities = jobs.Select((job, index) =>
                    new KeyValuePair<ProtoId<JobPrototype>, JobPriority>(job, index == 0 ? JobPriority.High : JobPriority.Low));
                profile = profile.WithJobPriorities(priorities)
                    .WithPreferenceUnavailable(PreferenceUnavailableMode.SpawnAsOverflow)
                    .WithAntagPreferences(antags.Select(a => new ProtoId<AntagPrototype>(a)).ToArray());
                prefs.SetProfile(players[i].UserId, 0, profile).Wait();
                ticker.ToggleReady(players[i], true);
            }

            Assert.That(ticker.PlayerGameStatuses.Values.Count(x => x == PlayerGameStatus.ReadyToPlay), Is.EqualTo(ready));
            var selection = server.System<Content.Server.Antag.AntagSelectionSystem>();
            var before = string.Join(",", players.Select((s, i) => plan(i).Antags.Length == 0 ? "-" : $"{i}:{selection.ValidAntagPreference(s, [plan(i).Antags[0]])}"));
            ticker.StartRound(true);
            var modes = server.EntMan.AllEntityQueryEnumerator<DynamicModeComponent>();
            modes.MoveNext(out _, out var m);
            Info = $"before[{before}] types={string.Join("/", m!.TypeCountWeights)} antags={string.Join("/", m.Antags.Select(a => $"{a.Rule.Id} {a.Cost} {a.MinSecurity} {a.MinPlayers} {a.Weight}"))} drafted={m.Drafted.Count} team={m.TeamChance}";
        });
        await server.WaitRunTicks(5);

        DynamicModeComponent? live = null;
        await server.WaitPost(() =>
        {
            var query = server.EntMan.AllEntityQueryEnumerator<DynamicModeComponent>();
            Assert.That(query.MoveNext(out _, out live));
        });
        await check(new Ctx(server, players, live!));
        await pair.CleanReturnAsync();
    }

    private sealed record Ctx(Robust.UnitTesting.RobustIntegrationTest.ServerIntegrationInstance Server,
        List<ICommonSession> Players,
        DynamicModeComponent Mode)
    {
        public string? Job(ICommonSession s)
        {
            var minds = Server.System<MindSystem>();
            return minds.TryGetMind(s, out var mind, out _) && Server.System<SharedJobSystem>().MindTryGetJobId(mind, out var job)
                ? job?.Id
                : null;
        }

        public bool Antag(ICommonSession s)
            => Server.System<MindSystem>().TryGetMind(s, out var mind, out _) && Server.System<RoleSystem>().MindIsAntagonist(mind);

        public string Describe() => string.Join(", ", Players.Select(p => $"{Job(p)}{(Antag(p) ? "*" : "")}"));
    }

    private static void NoTeams(DynamicModeComponent mode, params float[] types)
    {
        Set(mode, "TeamChance", 0f);
        Set(mode, "TypeCountWeights", types.ToList());
    }

    [Test]
    public async Task OnlyOfficerStaysOfficer()
    {
        await Play(m => NoTeams(m, 0, 1), i => i == 0
                ? new Plan(["SecurityOfficer", "Passenger"], ["Thief"])
                : new Plan(["Passenger"], []),
            20, 10, async ctx => await ctx.Server.WaitPost(() =>
            {
                Assert.That(ctx.Job(ctx.Players[0]), Is.EqualTo("SecurityOfficer"), ctx.Describe());
                Assert.That(ctx.Antag(ctx.Players[0]), Is.False);
                Assert.That(ctx.Mode.DraftLater, Is.True);
            }));
    }

    [Test]
    public async Task ShadowlingIsNeverChaplainOrOfficer()
    {
        await Play(m =>
            {
                Set(m, "TeamChance", 1f);
                Set(m, "Teams", m.Teams.Where(t => t.Rule.Id == "Shadowling").ToList());
            },
            i => i switch
            {
                < 4 => new Plan(["SecurityOfficer"], ["Shadowling"]),
                4 => new Plan(["Captain"], ["Shadowling"]),
                5 => new Plan(["Chaplain", "Passenger"], ["Shadowling"]),
                _ => new Plan(["Passenger"], []),
            },
            22, 10, async ctx => await ctx.Server.WaitPost(() =>
            {
                Assert.That(ctx.Mode.TeamRule, Is.Not.Null, ctx.Describe());
                Assert.That(ctx.Antag(ctx.Players[5]), Is.True, ctx.Describe());
                Assert.That(ctx.Job(ctx.Players[5]), Is.EqualTo("Passenger"));
                Assert.That(ctx.Players.Count(ctx.Antag), Is.EqualTo(1));
            }));
    }

    [Test]
    public async Task PurchaseSkipsVisitorsAndLateDraftWorks()
    {
        await Play(m =>
            {
                NoTeams(m, 0, 1);
                Set(m, "Antags", m.Antags.Where(a => a.Rule.Id == "SpyRuleRoundstart").ToList());
            },
            i => i < 2 ? new Plan(["SecurityOfficer"], []) : new Plan(["Passenger"], []),
            20, 10, async ctx =>
            {
                var prefs = ctx.Server.ResolveDependency<IServerPreferencesManager>();
                var minds = ctx.Server.System<MindSystem>();
                var visitor = ctx.Players[5];
                EntityUid body = default;
                EntityUid avatar = default;
                await ctx.Server.WaitPost(() =>
                {
                    Assert.That(ctx.Players.Any(ctx.Antag), Is.False);
                    Set(ctx.Mode, "DraftLater", true);
                    var profile = (HumanoidCharacterProfile) prefs.GetPreferences(visitor.UserId).Characters[0];
                    prefs.SetProfile(visitor.UserId, 0, profile.WithAntagPreferences([new ProtoId<AntagPrototype>("Spy")])).Wait();
                    body = visitor.AttachedEntity!.Value;
                    avatar = ctx.Server.EntMan.SpawnEntity("MobHuman", ctx.Server.EntMan.GetComponent<TransformComponent>(body).Coordinates);
                    Assert.That(minds.TryGetMind(visitor, out var mind, out _));
                    minds.Visit(mind, avatar);
                    Set(ctx.Mode, "NextPurchase", TimeSpan.Zero);
                });
                await ctx.Server.WaitRunTicks(5);
                await ctx.Server.WaitPost(() =>
                {
                    Assert.That(ctx.Antag(visitor), Is.False);
                    Assert.That(minds.TryGetMind(visitor, out var mind, out var comp));
                    Assert.That(comp!.OwnedEntity, Is.EqualTo(body));
                    minds.UnVisit(mind);
                    Assert.That(visitor.AttachedEntity, Is.EqualTo(body));
                    Set(ctx.Mode, "NextPurchase", TimeSpan.Zero);
                });
                await ctx.Server.WaitRunTicks(5);
                await ctx.Server.WaitPost(() =>
                {
                    Assert.That(ctx.Antag(visitor), Is.True, "late draft");
                    Assert.That(visitor.AttachedEntity, Is.EqualTo(body));
                    Assert.That(ctx.Mode.DraftLater, Is.False);
                });
            });
    }

    [Test]
    public async Task ShieldTakesOnlyRoleGrants()
    {
        await Play(m =>
            {
                NoTeams(m, 0, 1);
                Set(m, "Antags", m.Antags.Where(a => a.Rule.Id is "BlueshiftTraitor").ToList());
            },
            i => i < 2 ? new Plan(["SecurityOfficer"], [])
                : i == 2 ? new Plan(["Passenger"], ["Traitor"])
                : new Plan(["Passenger"], []),
            20, 10, async ctx =>
            {
                var agent = ctx.Players[2];
                var em = ctx.Server.EntMan;
                var minds = ctx.Server.System<MindSystem>();
                await ctx.Server.WaitPost(() =>
                {
                    Assert.That(minds.TryGetMind(agent, out var mind, out var comp));
                    Assert.That(minds.TryAddObjective(mind, comp!, "RRCardMailOpen"));
                });
                await ctx.Server.WaitRunTicks(10 * 60 * 8);
                EntityUid uplink = default;
                await ctx.Server.WaitPost(() =>
                {
                    var ticker = ctx.Server.System<GameTicker>();
                    var info = string.Join("; ", ticker.AllPreviousGameRules.Select(r => $"{r.Item1.TotalMinutes:0.0} {r.Item2}"));
                    var rules = em.AllEntityQueryEnumerator<AntagSelectionComponent, MetaDataComponent>();
                    while (rules.MoveNext(out var rule, out var sel, out var meta))
                        info += $"\n{meta.EntityPrototype?.ID} pre={sel.PreSelectedSessions.Values.Sum(v => v.Count)} done={sel.AssignmentComplete} minds={sel.AssignedMinds.Count} active={ticker.IsGameRuleActive(rule)}";
                    var antags = ctx.Server.System<Content.Server.Antag.AntagSelectionSystem>();
                    info += $"\npref={antags.ValidAntagPreference(agent, ["Traitor"])} drafted={ctx.Mode.Drafted.Count} later={ctx.Mode.DraftLater} budget={ctx.Mode.Budget} now={ticker.RoundDuration()} level={ticker.RunLevel}";
                    Assert.That(ctx.Antag(agent), Is.True, Info + info);
                    Assert.That(minds.TryGetMind(agent, out var mind, out _));
                    var query = em.AllEntityQueryEnumerator<StoreContractsComponent>();
                    while (query.MoveNext(out var uid, out var store))
                    {
                        if (store.Mind == mind)
                            uplink = uid;
                    }

                    Assert.That(em.HasComponent<UplinkComponent>(uplink), "uplink");
                    ctx.Server.System<ReputationSystem>().SetStoreMind((uplink, em.GetComponent<StoreContractsComponent>(uplink)), null);
                    em.AddComponent<MindShieldComponent>(agent.AttachedEntity!.Value);
                });
                await ctx.Server.WaitRunTicks(5);
                await ctx.Server.WaitPost(() =>
                {
                    Assert.That(ctx.Antag(agent), Is.False);
                    Assert.That(em.HasComponent<UplinkComponent>(uplink), Is.False);
                    Assert.That(minds.TryGetMind(agent, out _, out var comp));
                    var left = comp!.Objectives.Select(o => em.GetComponent<MetaDataComponent>(o).EntityPrototype?.ID).ToList();
                    Assert.That(left, Is.EquivalentTo(new[] { "RRCardMailOpen" }));
                });
            });
    }
}
