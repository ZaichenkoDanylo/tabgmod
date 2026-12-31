using System;

namespace HungerGames
{
    /// <summary>
    /// Fetches the server's map piece by piece for a player who doesn't have it. The player asks for each piece, a few at a
    /// time: the game's reliable channel holds only 64 packets, and what doesn't fit into it is lost, the game's own
    /// messages too. Pure, so it can be tested.
    /// </summary>
    public sealed class MapDownload
    {
        /// <summary>The client accepts messages of up to 20000 bytes.</summary>
        public const int Piece = 8000;
        /// <summary>No map comes near this; a server that says so is not to be believed.</summary>
        public const int Largest = 48 << 20;
        private const int AtOnce = 3;
        private const float AskAgain = 4f, GiveUp = 40f;

        public readonly ArenaConfig Config;
        private readonly Action<byte[]> _send;
        private byte[] _data;
        private bool[] _have;
        private int _next, _got;
        private float _lastPiece, _lastAsked;

        public bool Failed { get; private set; }
        /// <summary>The server won't send this map.</summary>
        public bool Refused { get; private set; }
        public float Progress => _have == null ? 0f : (float)_got / _have.Length;

        public MapDownload(ArenaConfig config, float now, Action<byte[]> send)
        {
            Config = config;
            _send = send;
            _lastPiece = _lastAsked = now;
            Ask(0);
        }

        private void Ask(int piece) => _send(Protocol.WriteWant(Config.Hash, piece));

        /// <summary>Takes a piece; the whole file once it is complete and right, otherwise null.</summary>
        public byte[] Take(byte[] message, float now)
        {
            if (Failed || !Protocol.TryReadPiece(message, out ulong hash, out int size, out int piece, out int start) || hash != Config.Hash)
                return null;
            if (size <= 0 || size > Largest)
            {
                Failed = Refused = true;
                return null;
            }
            int count = (size + Piece - 1) / Piece, length = message.Length - start;
            if (_data == null)
            {
                _data = new byte[size];
                _have = new bool[count];
                _next = 1;
            }
            if (size != _data.Length || piece >= count || length != Math.Min(Piece, size - piece * Piece))
                return null;
            _lastPiece = _lastAsked = now;
            if (_have[piece])
                return null;
            Buffer.BlockCopy(message, start, _data, piece * Piece, length);
            _have[piece] = true;
            _got++;
            // One comes, one goes out; after the first, as many as may be under way.
            for (int i = _got == 1 ? AtOnce : 1; i > 0 && _next < count; i--)
                Ask(_next++);
            if (_got < count)
                return null;
            if (MapFile.Hash(_data) == Config.Hash)
                return _data;
            Failed = true;
            return null;
        }

        /// <summary>Now and then: asks again for what got lost.</summary>
        public void Tick(float now)
        {
            if (Failed)
                return;
            if (now - _lastPiece > GiveUp)
            {
                Failed = true;
                return;
            }
            if (now - _lastAsked < AskAgain)
                return;
            _lastAsked = now;
            if (_have == null)
                Ask(0);
            else
                for (int i = 0, asked = 0; i < _next && asked < AtOnce; i++)
                    if (!_have[i])
                    {
                        Ask(i);
                        asked++;
                    }
        }
    }
}
