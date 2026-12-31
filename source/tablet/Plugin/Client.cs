using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>A player's side: asks the server, and shows and does what it says.</summary>
    internal static class Client
    {
        private static float _asked = -10f, _newsUntil, _bountyUntil, _jarUntil;
        private static string _news;

        internal static void Clear()
        {
            Menu.Close();
            Marks.Clear();
            LuckyThings.Clear();
            _news = null;
            _bountyUntil = _jarUntil = 0f;
        }

        internal static void Send(Message m) => ServerConnector.Instance.SendMessageToServer((EventCode)Message.EventCode, m.Write(), true);

        /// <summary>The trigger of a tablet was pulled.</summary>
        internal static void Ask(int item)
        {
            if (Menu.Open || Time.unscaledTime - _asked < 0.5f)
                return;
            _asked = Time.unscaledTime;
            if (PhotonServerConnector.IsNetworkMatch)
                Send(new Message { What = item == Item.CursedId ? Message.Kind.AskCurses : item == Item.WeaponsId ? Message.Kind.AskWeapons : Message.Kind.Ask });
        }

        internal static void Use(Effect effect, byte first, byte second) =>
            Send(new Message { What = Message.Kind.Use, Number = (byte)effect, First = first, Second = second });

        internal static void UseWeapon(int weapon) => Send(new Message { What = Message.Kind.UseWeapon, Weapons = new[] { weapon } });

        internal static void UseCurse(byte curse, byte player) => Send(new Message { What = Message.Kind.UseCurse, Number = curse, First = player });

        internal static void Hear(byte[] data)
        {
            Message m = Message.Read(data);
            if (m == null)
                return;
            PhotonServerHandler game = PhotonServerHandler.instance;
            switch (m.What)
            {
                case Message.Kind.AskVersion:
                    Send(new Message { What = Message.Kind.AnswerVersion, Number = Message.Version });
                    if (m.Number != Message.Version)
                        Tell("Планшет має іншу версію, ніж на сервері. Онови мод.", 30f);
                    break;
                case Message.Kind.Choices:
                    if (Holding(Item.Id))
                        Menu.Show(m.Players);
                    break;
                case Message.Kind.CurseChoices:
                    if (Holding(Item.CursedId))
                        Menu.Show(m.Players, m.Curses);
                    break;
                case Message.Kind.WeaponChoices:
                    if (Holding(Item.WeaponsId))
                        Menu.Show(m.Weapons);
                    break;
                case Message.Kind.CurseNews:
                    // The weapons plugin tells the victim about its own curses.
                    if (!IsMe(game, m.First) || m.Number < Curses.Ours)
                        Tell(CurseTexts.News(m.Name, m.OtherName, m.Seconds, IsMe(game, m.First)), 5f);
                    break;
                case Message.Kind.Used:
                    if (m.Number == (byte)Refusal.None)
                    {
                        int used = Item.All[Mathf.Min(m.First, Item.All.Length - 1)];
                        Remove(used);
                        if (used == Item.WeaponsId)
                            Tell("Зброя лежить біля твоїх ніг", 4f);
                    }
                    else
                        Tell(Why((Refusal)m.Number), 4f);
                    break;
                case Message.Kind.Seen:
                    if (game != null)
                        Marks.Seen(game, m);
                    break;
                case Message.Kind.Cars:
                    if (game != null)
                        FallingCar.Fall(game, m);
                    break;
                case Message.Kind.Toss:
                    Shove.Toss();
                    break;
                case Message.Kind.Move:
                    Shove.Move(new Vector3(m.X, m.Y, m.Z));
                    break;
                case Message.Kind.Spots:
                    LuckyThings.Add(m.Spots);
                    break;
                case Message.Kind.Luck:
                    LuckyThings.Came(m, IsMe(game, m.First));
                    break;
                case Message.Kind.Spin:
                    LuckyThings.Spin(m.Id, (Luck)m.Number);
                    break;
                case Message.Kind.Broken:
                    LuckyThings.Break(m.Id);
                    break;
                case Message.Kind.Cursed:
                    if (game != null)
                        TimedCurse.Put(game, m);
                    break;
                case Message.Kind.Boom:
                    Blast.Go(new Vector3(m.X, m.Y, m.Z));
                    break;
                case Message.Kind.Heal:
                    PlayerDeath health = Player.localPlayer != null ? Player.localPlayer.m_playerDeath : null;
                    if (health != null && !health.dead && !health.isDown && health.health < 100f)
                        health.SyncNetworkHealth(100f);
                    break;
                case Message.Kind.Hands:
                    if (m.Weapons.Length > 0)
                        Change(m.Weapons[0], m.Weapons.Length > 1 ? m.Weapons[1] : (int?)null);
                    break;
                case Message.Kind.Jar:
                    if (game == null)
                        break;
                    var floor = new Vector3(m.X, m.Y, m.Z);
                    Jar.Put(floor, Mathf.Clamp(m.Seconds, 1f, 60f));
                    if (!IsMe(game, m.First))
                        break;
                    _jarUntil = Time.unscaledTime + m.Seconds;
                    // To the middle, and out of the car.
                    Shove.Move(floor + Vector3.up * 1.15f);
                    break;
                case Message.Kind.BountyOver:
                    if (IsMe(game, m.First))
                        _bountyUntil = 0f;
                    Tell(Texts.BountyOver((BountyEnd)m.Number, m.Name, m.OtherName, IsMe(game, m.First), IsMe(game, m.Second)), 5f);
                    break;
                case Message.Kind.News:
                    byte me = game != null && game.LocalPlayer != null ? game.LocalPlayer.PlayerIndex : byte.MaxValue;
                    if ((Effect)m.Number == Effect.Bounty && m.First == me)
                        _bountyUntil = Time.unscaledTime + 60f;
                    Tell(Texts.News((Effect)m.Number, m.Name, m.OtherName, m.First == me, m.Second == me), 5f);
                    break;
            }
        }

        private static bool IsMe(PhotonServerHandler game, byte player) => game != null && game.LocalPlayer != null && game.LocalPlayer.PlayerIndex == player;

        private static string Why(Refusal no)
        {
            switch (no)
            {
                case Refusal.NoTarget: return "Цього гравця вже не дістати, обери іншого";
                case Refusal.NoCars: return "Машини скінчилися, обери щось інше";
                case Refusal.EmptyHands: return "Тут хтось без зброї, обери іншого";
                case Refusal.InJar: return "Цей гравець уже в банці, обери іншого";
                case Refusal.HasBounty: return "За цього гравця вже дають нагороду, обери іншого";
                case Refusal.NoWeapon: return "Цієї зброї в матчі немає, обери іншу";
                case Refusal.HasCurse: return "Цей гравець уже має таке прокляття, обери інше";
                case Refusal.NoTablet: return "Цей планшет уже використаний";
                default: return "Зараз планшет не працює";
            }
        }

        internal static void Tell(string text, float seconds)
        {
            _news = text;
            _newsUntil = Time.unscaledTime + seconds;
        }

        private static bool Holding(int item)
        {
            Player player = Player.localPlayer;
            if (player == null || player.m_playerDeath != null && (player.m_playerDeath.dead || player.m_playerDeath.isDown) || player.m_weaponHandler == null)
                return false;
            return IsIt(player.m_weaponHandler.rightWeapon, item) || IsIt(player.m_weaponHandler.leftWeapon, item);
        }

        private static bool IsIt(Weapon weapon, int item)
        {
            var pickup = weapon != null ? weapon.GetComponent<Pickup>() : null;
            return pickup != null && pickup.m_itemIndex == item;
        }

        /// <summary>It is used up: out of the hands, or wherever it was put meanwhile.</summary>
        private static void Remove(int item) => Change(item, null);

        /// <summary>A weapon goes, and another may come in its place.</summary>
        private static void Change(int item, int? instead)
        {
            Player player = Player.localPlayer;
            if (player == null || player.m_weaponHandler == null || player.m_inventory == null)
                return;
            WeaponHandler hands = player.m_weaponHandler;
            Inventory inventory = player.m_inventory;
            Inventory.WeaponSlot[] slots = new[] { hands.CurrentWeapon, Pickup.EquipSlots.WeaponSlot01, Pickup.EquipSlots.WeaponSlot02, Pickup.EquipSlots.WeaponSlot03 }
                .Select(inventory.GetWeaponSlot).Where(s => s != null).ToArray();
            // It may be in either hand. Out of the first one, the game moves what the second one holds there.
            Inventory.WeaponSlot slot = slots.FirstOrDefault(s => HandWith(s, item) != null);
            if (slot != null)
                HandWith(slot, item).EquipWeapon(null);
            else
                inventory.RemoveItem(item, 1);
            if (instead != null && LootDatabase.Instance.HasDataEntry(instead.Value))
            {
                Pickup made = LootDatabase.Instance.GetDataEntry(instead.Value).pickup;
                // Where the old one was, if it fits there: two hands may not be free.
                Inventory.WeaponSlot room = (slot == null ? slots : new[] { slot }.Concat(slots)).FirstOrDefault(s => s.HasSpaceForWeapon(made));
                if (room == null)
                    inventory.DropItem(new Inventory.Stack(made, 1));
                else
                {
                    bool second = room.Slot01.WeaponInSlot != null;
                    room.EquipWeapon(made);
                    // One full magazine, because the new owner may have no rounds for it.
                    if (made.Gun != null)
                        (second ? room.Slot02 : room.Slot01).ammo = made.Gun.bulletsInMag;
                }
            }
            // Draws the hands anew and tells the others.
            hands.CurrentWeapon = hands.CurrentWeapon;
            InventoryUI.Redraw();
        }

        private static Inventory.WeaponSlot.SubWeaponSlot HandWith(Inventory.WeaponSlot slot, int item) =>
            new[] { slot.Slot01, slot.Slot02 }.FirstOrDefault(h => h.WeaponInSlot != null && h.WeaponInSlot.m_itemIndex == item);

        internal static void Update()
        {
            if (Menu.Open && (PhotonServerHandler.instance == null || !Holding(Menu.Tablet)))
                Menu.Close();
            Marks.Update();
            LuckyThings.Update();
        }

        internal static void Draw()
        {
            Marks.Draw();
            LuckyThings.Draw();
            TimedCurse.Draw();
            Menu.Draw();
            if (_jarUntil > Time.unscaledTime && Event.current.type == EventType.Repaint)
                Pen.Text("Банка відкриється за " + Mathf.CeilToInt(_jarUntil - Time.unscaledTime) + " с", 0.80f, 24, new Color(0.7f, 0.9f, 1f));
            if (_bountyUntil > Time.unscaledTime && Event.current.type == EventType.Repaint)
                Pen.Text("За твою голову дають скарб. Протримайся " + Mathf.CeilToInt(_bountyUntil - Time.unscaledTime) + " с", 0.84f, 24, new Color(1f, 0.8f, 0.3f));
            if (_news != null && Time.unscaledTime < _newsUntil && Event.current.type == EventType.Repaint)
                Pen.Text(_news, 0.19f, 30, Color.white);
        }
    }

    public static class Texts
    {
        public static readonly string[] Titles = { "Засвітити", "Скинути 3 машини", "Підкинути в небо", "Поміняти місцями", "Нагорода за голову", "Слизькі руки", "Обмін зброєю", "Банка" };
        public static readonly string[] Hints =
        {
            "Усі бачать гравця крізь стіни й на карті",
            "Просто на голову",
            "Навіть із будинку, крізь дах",
            "Двох гравців, можна й себе з кимось",
            "Хвилину за гравця дають скарб, а його місце час від часу видно",
            "Зброя вилітає з рук на кілька метрів",
            "Двоє міняються зброєю, можна й себе з кимось",
            "15 секунд за склом: ні вийти, ні вистрілити"
        };

        /// <summary>These need two players.</summary>
        public static bool ForTwo(Effect effect) => effect == Effect.Swap || effect == Effect.Trade;

        public static string BountyOver(BountyEnd end, string victim, string winner, bool iWasIt, bool iWon)
        {
            switch (end)
            {
                case BountyEnd.Lived: return iWasIt ? "Скарб твій! Він лежить поруч" : victim + " рятується і забирає скарб";
                case BountyEnd.Killed: return iWon ? "Нагорода твоя! Вона лежить поруч" : winner + " забирає нагороду за гравця " + victim;
                default: return "Нагорода за гравця " + victim + " нікому не дісталася";
            }
        }

        /// <param name="first">The reader is the first of the two.</param>
        public static string News(Effect effect, string name, string other, bool first, bool second)
        {
            switch (effect)
            {
                case Effect.Reveal: return first ? "Планшет засвітив тебе!" : "Планшет засвітив гравця " + name;
                case Effect.Cars: return first ? "На тебе летять 3 машини, тікай!" : "На гравця " + name + " летять 3 машини";
                case Effect.Bounty: return first ? "За твою голову дають скарб!" : "За гравця " + name + " дають скарб!";
                case Effect.Jar: return first ? "Тебе закрили в банці!" : "Гравець " + name + " сидить у банці";
                case Effect.Butter: return first ? "Зброя вислизнула в тебе з рук!" : "У гравця " + name + " слизькі руки";
                case Effect.Trade: return first || second ? "Тебе поміняли зброєю з гравцем " + (first ? other : name) : name + " та " + other + " помінялися зброєю";
                case Effect.Toss: return first ? "Полетіли!" : "Гравець " + name + " летить у небо";
                default:
                    return first || second ? "Тебе поміняли місцями з гравцем " + (first ? other : name) : name + " та " + other + " помінялися місцями";
            }
        }
    }
}
