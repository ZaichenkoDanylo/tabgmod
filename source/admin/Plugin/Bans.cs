using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HungerGames.Admin
{
    /// <summary>Who may not come in any more, by the account that Epic has confirmed: a name can be changed. One line each: the account, a tab, the name.</summary>
    public sealed class Bans
    {
        // As many as fit in one message to the panel.
        private const int Most = 200;
        private readonly string _path;
        private readonly List<Banned> _all = new List<Banned>();

        public Bans(string path)
        {
            _path = path;
            if (!File.Exists(path))
                return;
            foreach (string line in File.ReadAllLines(path))
            {
                string[] parts = line.Split(new[] { '\t' }, 2);
                if (parts[0].Trim().Length > 0)
                    _all.Add(new Banned { Id = parts[0].Trim(), Name = parts.Length > 1 ? parts[1].Trim() : "" });
            }
        }

        public Banned[] All => _all.Take(Most).ToArray();

        public bool Has(string id) => !string.IsNullOrEmpty(id) && _all.Any(b => b.Id == id);

        public bool Add(string id, string name)
        {
            if (string.IsNullOrEmpty(id) || _all.Count >= Most)
                return false;
            if (!Has(id))
                _all.Add(new Banned { Id = id, Name = string.Join(" ", (name ?? "").Split(new[] { '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) });
            Save();
            return true;
        }

        public bool Remove(string id)
        {
            if (_all.RemoveAll(b => b.Id == id) == 0)
                return false;
            Save();
            return true;
        }

        private void Save() => File.WriteAllLines(_path, _all.Select(b => b.Id + "\t" + b.Name).ToArray());
    }
}
