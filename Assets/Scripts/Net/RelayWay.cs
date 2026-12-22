using System;
using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

/// How friends from the internet get into the game of the host.
public interface IWay : IDisposable
{
    Router.Step Now { get; }
    /// For the friends, once it is open.
    string Code { get; }
    /// Why not, in words for the player.
    string Problem { get; }
}

/// Through a server of Unity in the middle, which works behind every router. Nobody needs an account: every computer
/// signs in without a name. The game has to belong to a project in the Unity Cloud (Project Settings > Services).
public sealed class RelayWay : IWay
{
    public static bool Ready => !string.IsNullOrEmpty(Application.cloudProjectId);
    /// Only for tests with two games on one computer.
    public static string Profile;

    public Router.Step Now { get; private set; }
    public string Code { get; private set; }
    public string Problem { get; private set; }
    bool gone;

    /// 'open' gets what the link needs to be reached there, and says whether that worked.
    public RelayWay(int friends, Func<RelayServerData, bool> open) => Work(friends, open);

    async void Work(int friends, Func<RelayServerData, bool> open)
    {
        try
        {
            await SignIn();
            if (gone) return;
            var place = await RelayService.Instance.CreateAllocationAsync(friends);
            if (gone) return;
            // first there, then the code: without a sign of life the place is given away after a few seconds
            if (!open(place.ToRelayServerData("dtls"))) { Fail("The connection could not be opened"); return; }
            string code = await RelayService.Instance.GetJoinCodeAsync(place.AllocationId);
            if (gone || Now == Router.Step.Failed) return;
            Code = code;
            Now = Router.Step.Open;
        }
        catch (Exception e) { if (!gone) Fail(Words(e)); }
    }

    /// The server has given the place away, or the internet is gone.
    public void Lost() => Fail("The invite has ended, open a new one");

    void Fail(string why) { (Code, Problem, Now) = (null, why, Router.Step.Failed); }
    public void Dispose() => gone = true;

    // ------------------------------------------------------------------ the friend
    /// Codes of the relay are short and have no dots.
    public static bool Looks(string text) => Plain(text) is { Length: >= 6 and <= 8 } s && Array.TrueForAll(s.ToCharArray(), c => c < 128 && char.IsLetterOrDigit(c));
    static string Plain(string text) => text.Trim().Replace("-", "").Replace(" ", "").ToUpperInvariant();

    public static async Task<RelayServerData> Find(string code)
    {
        await SignIn();
        return (await RelayService.Instance.JoinAllocationAsync(Plain(code))).ToRelayServerData("dtls");
    }

    static async Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            var with = new InitializationOptions();
            if (Profile != null) with.SetProfile(Profile);
            await UnityServices.InitializeAsync(with);
        }
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    public static string Words(Exception e)
    {
        Debug.LogWarning("Relay: " + e.Message);
        if (e is RelayServiceException r)
            return r.Reason is RelayExceptionReason.JoinCodeNotFound or RelayExceptionReason.InvalidRequest or RelayExceptionReason.InvalidArgument ? "No game with that invite code"
                : r.Reason == RelayExceptionReason.NetworkError ? "No internet connection" : "The invite server doesn't answer, try again";
        return Application.internetReachability == NetworkReachability.NotReachable ? "No internet connection" : "The invite server doesn't answer, try again";
    }
}
