using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Client
{
    /// <summary>Watching the others after the last death. The game does it by itself, but knows only teammates.</summary>
    internal static class Watch
    {
        /// <summary>The server said that the player is out for good. Until then the game shows only teammates.</summary>
        internal static bool Anyone;

        internal static bool Active => Anyone && Chests.Try(Watches, false);

        private static bool Watches()
        {
            PhotonServerHandler game = PhotonServerHandler.instance;
            return game != null && game.IsSpectating && !game.GameEnded && game.LocalPlayer != null && game.LocalPlayer.IsDead;
        }

        /// <summary>The game leaves the eyes of the dead open until their body is gone, and two views would fight for the screen.</summary>
        internal static void Close(Player player)
        {
            if (player != null && player.m_playerCamera != null)
                player.m_playerCamera.gameObject.SetActive(false);
        }
    }

    [CanDoWithout("Choosing whom to watch")]
    [HarmonyPatch(typeof(PhotonServerHandler), "SearchForNewSpectator")]
    internal static class WatchAnyone
    {
        private static void Prefix(ref bool __1)
        {
            if (Watch.Anyone)
                __1 = true;
        }
    }

    [CanDoWithout("Closing the view of the dead")]
    [HarmonyPatch(typeof(PhotonServerHandler), "AssignNewSpectator", typeof(TABGPlayerClient))]
    internal static class OneView
    {
        private static void Prefix()
        {
            if (ClientPlugin.InMatch || Watch.Anyone)
                Watch.Close(Player.spectatingPlayer);
        }

        private static void Postfix(TABGPlayerClient __0)
        {
            if ((ClientPlugin.InMatch || Watch.Anyone) && __0 != null && PhotonServerHandler.instance.LocalPlayer.IsDead)
                Watch.Close(Player.localPlayer);
        }
    }
}
