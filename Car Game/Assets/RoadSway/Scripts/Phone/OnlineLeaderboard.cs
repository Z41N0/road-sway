using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif

namespace RoadSway
{
    /// <summary>What the leaderboard panel can show.</summary>
    public enum LeaderboardStatus
    {
        /// <summary>No Google Play Games here (a PC, or the IDs are not set up yet).</summary>
        NotAvailable,

        /// <summary>No internet connection.</summary>
        Offline,

        /// <summary>The player is not signed in to Google Play Games.</summary>
        SignedOut,

        Loading,
        Ready,
        Failed,
    }

    /// <summary>One line of the leaderboard.</summary>
    public struct LeaderboardEntry
    {
        public int Rank;
        public string Name;
        public long Meters;
        public bool IsPlayer;
    }

    public sealed class LeaderboardResult
    {
        public LeaderboardStatus Status;
        public readonly List<LeaderboardEntry> Entries = new List<LeaderboardEntry>();

        /// <summary>The player's own score on the leaderboard (0 if none yet).</summary>
        public long PlayerMeters;

        /// <summary>True when Google Play could only give its last saved copy (offline).</summary>
        public bool Stale;

        public LeaderboardResult(LeaderboardStatus status)
        {
            Status = status;
        }
    }

    /// <summary>The "best distance" leaderboard on Google Play Games.
    /// The game signs in quietly when it starts (Google Play shows a small "welcome" banner),
    /// sends the best distance whenever it improves, and sends it again later if the phone was
    /// offline or signed out at the time. Every call is safe on a PC or before the leaderboard
    /// is set up: it simply reports <see cref="LeaderboardStatus.NotAvailable"/>.</summary>
    public static class OnlineLeaderboard
    {
        /// <summary>How many of the top players the panel shows.</summary>
        public const int TopCount = 10;

        // The best distance Google Play has confirmed, so the same score is not sent twice.
        const string SentKey = RoadSwayGame.Key + "LeaderboardSent";

        static long localBest;

        public static bool Online
        {
            get { return Application.internetReachability != NetworkReachability.NotReachable; }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool activated;
        static bool signingIn;

        /// <summary>True on an Android build whose Play Games IDs have been set up.</summary>
        public static bool Available
        {
            get
            {
                if (string.IsNullOrEmpty(PlayGamesIds.BestDistanceLeaderboard))
                    return false;
                // The game's Play Games ID, written by "ROAD SWAY > Set up Google Play Games".
                var settings = PlayGamesSettings.LoadInstance();
                return settings != null && !string.IsNullOrEmpty(settings.AppId);
            }
        }

        public static bool SignedIn
        {
            get { return activated && PlayGamesPlatform.Instance.IsAuthenticated(); }
        }

        /// <summary>Game start: a quiet sign-in (no window opens if the player said no before).</summary>
        public static void Start(float bestMeters)
        {
            localBest = Math.Max(localBest, (long)bestMeters);
            if (!Available)
                return;
            PlayGamesPlatform.Activate();
            activated = true;
            signingIn = true;
            PlayGamesPlatform.Instance.Authenticate(status =>
            {
                signingIn = false;
                if (status == SignInStatus.Success)
                    SendBest();
            });
        }

        /// <summary>The SIGN IN button: opens Google's sign-in window.</summary>
        public static void SignIn(Action<bool> done)
        {
            if (!Available || !Online)
            {
                done(false);
                return;
            }
            if (!activated)
            {
                PlayGamesPlatform.Activate();
                activated = true;
            }
            PlayGamesPlatform.Instance.ManuallyAuthenticate(status =>
            {
                bool ok = status == SignInStatus.Success;
                if (ok)
                    SendBest();
                done(ok);
            });
        }

        /// <summary>Call after every run: sends the best distance if it beats what was sent.</summary>
        public static void SubmitBest(float bestMeters)
        {
            localBest = Math.Max(localBest, (long)bestMeters);
            SendBest();
        }

        static void SendBest()
        {
            long best = localBest;
            if (!SignedIn || best <= 0 || best <= PlayerPrefs.GetInt(SentKey, 0))
                return;
            PlayGamesPlatform.Instance.ReportScore(
                best,
                PlayGamesIds.BestDistanceLeaderboard,
                ok =>
                {
                    if (!ok || best <= PlayerPrefs.GetInt(SentKey, 0))
                        return;
                    PlayerPrefs.SetInt(SentKey, (int)Math.Min(best, int.MaxValue));
                    PlayerPrefs.Save();
                }
            );
        }

        /// <summary>Loads the top players (and the player's own place if lower down).</summary>
        public static void Load(Action<LeaderboardResult> done)
        {
            if (!Available)
            {
                done(new LeaderboardResult(LeaderboardStatus.NotAvailable));
                return;
            }
            if (!SignedIn)
            {
                done(
                    new LeaderboardResult(
                        !Online ? LeaderboardStatus.Offline
                        : signingIn ? LeaderboardStatus.Loading
                        : LeaderboardStatus.SignedOut
                    )
                );
                return;
            }
            SendBest();
            PlayGamesPlatform.Instance.LoadScores(
                PlayGamesIds.BestDistanceLeaderboard,
                LeaderboardStart.TopScores,
                TopCount,
                LeaderboardCollection.Public,
                LeaderboardTimeSpan.AllTime,
                data =>
                {
                    if (!data.Valid)
                    {
                        done(
                            new LeaderboardResult(
                                Online ? LeaderboardStatus.Failed : LeaderboardStatus.Offline
                            )
                        );
                        return;
                    }
                    var scores = new List<UnityEngine.SocialPlatforms.IScore>(data.Scores);
                    var player = data.PlayerScore;
                    string playerId = PlayGamesPlatform.Instance.GetUserId();
                    bool playerListed = scores.Exists(s => s.userID == playerId);
                    if (player != null && player.value > 0 && !playerListed)
                        scores.Add(player);
                    var ids = scores.ConvertAll(s => s.userID).ToArray();
                    PlayGamesPlatform.Instance.LoadUsers(
                        ids,
                        profiles =>
                        {
                            var names = new Dictionary<string, string>();
                            if (profiles != null)
                                foreach (var p in profiles)
                                    if (p != null && p.id != null)
                                        names[p.id] = p.userName;
                            var result = new LeaderboardResult(LeaderboardStatus.Ready)
                            {
                                Stale = data.Status == ResponseStatus.SuccessWithStale,
                                PlayerMeters = player != null ? player.value : 0,
                            };
                            foreach (var s in scores)
                                result.Entries.Add(
                                    new LeaderboardEntry
                                    {
                                        Rank = s.rank,
                                        Name = names.TryGetValue(s.userID, out string name)
                                            ? name
                                            : "",
                                        Meters = s.value,
                                        IsPlayer = s.userID == playerId,
                                    }
                                );
                            done(result);
                        }
                    );
                }
            );
        }
#else
        // A PC (or the Unity editor): there is no Google Play Games, the panel says so.
        public static bool Available
        {
            get { return false; }
        }

        public static bool SignedIn
        {
            get { return false; }
        }

        public static void Start(float bestMeters)
        {
            localBest = Math.Max(localBest, (long)bestMeters);
        }

        public static void SignIn(Action<bool> done)
        {
            done(false);
        }

        public static void SubmitBest(float bestMeters)
        {
            localBest = Math.Max(localBest, (long)bestMeters);
        }

        public static void Load(Action<LeaderboardResult> done)
        {
            done(new LeaderboardResult(LeaderboardStatus.NotAvailable));
        }
#endif
    }
}
