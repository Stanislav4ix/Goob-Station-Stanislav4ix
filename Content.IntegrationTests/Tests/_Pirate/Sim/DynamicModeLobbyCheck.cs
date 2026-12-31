// SPDX-License-Identifier: AGPL-3.0-or-later

#nullable enable
using System.Linq;
using System.Reflection;
using Content.Client.UserInterface.Systems.Chat;
using Content.Server.GameTicking;
using Content.Server.Voting.Managers;
using Content.Shared.CCVar;
using Robust.Client.UserInterface;
using Robust.Shared.Localization;

namespace Content.IntegrationTests.Tests._Pirate.Sim;

[TestFixture, NonParallelizable]
public sealed class DynamicModeReviewCheckLobby
{
    [Test]
    public async Task VotedPresetExtendsLobbyOnce()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true, DummyTicker = false, Connected = true, InLobby = true });
        var server = pair.Server;
        var client = pair.Client;
        var ticker = server.System<GameTicker>();
        var votes = (VoteManager) server.ResolveDependency<IVoteManager>();
        var start = typeof(GameTicker).GetField("_roundStartTime", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var apply = typeof(VoteManager).GetMethod("ApplyVotedPreset", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var text = "";

        double Pick(string preset)
        {
            var before = (TimeSpan) start.GetValue(ticker)!;
            apply.Invoke(votes, [preset]);
            Assert.That(ticker.Preset?.ID, Is.EqualTo(preset));
            return ((TimeSpan) start.GetValue(ticker)! - before).TotalSeconds;
        }

        int Messages() => client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>()
            .History.Count(m => m.Item2.Message.Contains(text));

        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCVars.GameLobbyDuration, 600);
            ticker.RestartRound();
            text = server.ResolveDependency<ILocalizationManager>().GetString("dynamic-mode-voted");
            Assert.That(text, Does.StartWith("Цей режим сильно"));
            Assert.That(Pick("Blueshift"), Is.Zero);
            Assert.That(Pick("DynamicMode"), Is.EqualTo(90));
            Assert.That(Pick("DynamicMode"), Is.Zero);
        });
        await pair.RunTicksSync(20);
        await client.WaitPost(() => Assert.That(Messages(), Is.EqualTo(1)));

        await server.WaitPost(() =>
        {
            ticker.RestartRound();
            Assert.That(ticker.Preset?.ID, Is.EqualTo("DynamicMode"));
            Assert.That(Pick("DynamicMode"), Is.EqualTo(90));
        });
        await pair.RunTicksSync(20);
        await client.WaitPost(() => Assert.That(Messages(), Is.EqualTo(2)));
        await pair.CleanReturnAsync();
    }
}
