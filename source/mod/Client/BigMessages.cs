using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using Landfall.Network;

namespace HungerGames.Client
{
    /// <summary>
    /// The server tells everything about the match in one message when a player joins. The game takes no more than 20000 bytes,
    /// though its server sends up to 81920. With many cars on the map the message was longer, got lost, and the map never appeared.
    /// </summary>
    [CanDoWithout("Joining a match with many cars")]
    [HarmonyPatch(typeof(UnityTransportClientNetworker), "Join")]
    internal static class BigMessages
    {
        private const int Own = 20000, Enough = 81920;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var all = code.ToList();
            var size = all.Where(c => c.opcode == OpCodes.Ldc_I4 && (int)c.operand == Own).ToList();
            if (size.Count == 1)
                size[0].operand = Enough;
            else
                ClientPlugin.Log.LogWarning("The size of messages is not where it was; with many cars the map may not load.");
            return all;
        }
    }
}
