using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Economy;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// Bot behaviour for the shift. With <c>-autostart</c> a bot starts the shift at the clipboard (and, with <c>-shifts n</c>, presses "Another shift" after each
    /// summary until n shifts have been played). It also tells the core-loop bot where plugs are wanted: the building that is Requesting and in the dark,
    /// and which plug can be moved away because its building is Quiet.
    /// </summary>
    public class ShiftBot : IBotBehaviour
    {
        private readonly bool _autostart = LaunchArgs.Has("-autostart");
        private readonly int _shifts = LaunchArgs.Has("-shifts") ? int.Parse(LaunchArgs.Get("-shifts"), System.Globalization.CultureInfo.InvariantCulture) : 1;
        private readonly float _lobbyWait = LaunchArgs.Has("-lobbywait") ? float.Parse(LaunchArgs.Get("-lobbywait"), System.Globalization.CultureInfo.InvariantCulture) : 4f;
        private float _wait;
        private int _summariesSeen;
        private float _bestDist = float.MaxValue, _stuckFor, _sidestep;
        private int _sidesteps;
        private float _side = float.NaN, _blindFor;
        private ShiftState _lastState = (ShiftState)255;
        private float _summaryAt;
        private float _nextLog;
        private readonly bool _botBuy = LaunchArgs.Get("-botbuy") != "off";
        private bool _shopDone;
        private float _nextBuy, _doneAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            BotExtensions.Factories.Insert(0, seed => new ShiftBot());   // before the core loop: starting the shift comes first
            CoreLoopBot.ChooseFreeSocket = ChooseFreeSocket;
            CoreLoopBot.ChooseSocketToUnplug = ChooseSocketToUnplug;
            CoreLoopBot.PlugWanted = PlugWanted;
        }

        // ---------- what the core-loop bot asks ----------

        private static bool ShiftRunning => ShiftNet.Instance != null && ShiftNet.Instance.State == ShiftState.Running;

        private static bool Needy(BuildingNet b) => b.IsSpawned && b.Requesting && !b.Powered && b.Socket != null && !b.Socket.Occupied;

        private static bool PlugWanted()
        {
            if (!ShiftRunning) { return false; }
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (Needy(b)) { return true; }
            }
            return false;
        }

        /// <summary>The hungriest building in the dark (the least happy one first), now and then a random one so overloads and wasted trips still happen.</summary>
        private static PowerSocket ChooseFreeSocket(System.Random rng)
        {
            BuildingNet best = null;
            var needy = new System.Collections.Generic.List<BuildingNet>();
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (!Needy(b)) { continue; }
                needy.Add(b);
                if (best == null || (best.Angry && !b.Angry) || (best.Angry == b.Angry && b.Happiness < best.Happiness)) { best = b; }
            }
            if (needy.Count == 0) { return null; }
            BuildingNet pick = rng.NextDouble() < 0.8 ? best : needy[rng.Next(needy.Count)];
            return pick.Socket;
        }

        /// <summary>A plugged cable whose building is Quiet, while another building waits in the dark: that plug should move.</summary>
        private static PowerSocket ChooseSocketToUnplug()
        {
            if (!ShiftRunning) { return null; }
            bool somebodyWaits = false;
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (Needy(b)) { somebodyWaits = true; break; }
            }
            if (!somebodyWaits) { return null; }
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b.IsSpawned && !b.Requesting && b.Socket != null && b.Socket.Occupied) { return b.Socket; }
            }
            return null;
        }

        // ---------- this bot ----------

        public bool Act(PlayerController me, ref PlayerFrame f, float dt)
        {
            ShiftNet shift = ShiftNet.Instance;
            if (shift == null || !shift.IsSpawned) { return false; }
            ShiftState state = shift.State;
            if (state != _lastState)
            {
                if (state == ShiftState.Summary) { _summaryAt = Time.realtimeSinceStartup; _summariesSeen++; _shopDone = false; }
                _lastState = state;
                _wait = 0f;
            }

            if (_autostart && shift.IsServer && state == ShiftState.Summary && shift.RunOver && !shift.RunScreen && Time.realtimeSinceStartup - _summaryAt > 2f)
            {
                shift.HostShowRun();   // the last shift of a run: the "Run results" button
                Debug.Log("[ShiftBot] opens the end-of-run screen");
            }
            if (_autostart && shift.IsServer && state == ShiftState.Summary && _summariesSeen < _shifts)
            {
                float since = Time.realtimeSinceStartup - _summaryAt;
                UpgradeNet up = shift.Upgrades;
                if (_botBuy && up != null && up.Model != null && !UpgradeNet.Disabled && since > 3f)
                {
                    // the shop: open it, buy what the policy wants (one thing every 0.7 s), then on to the next shift
                    if (!up.ShopOpen && !_shopDone) { up.HostSetShop(true); }
                    if (!_shopDone && Time.realtimeSinceStartup >= _nextBuy)
                    {
                        _nextBuy = Time.realtimeSinceStartup + 0.7f;
                        int pick = BotShopPolicy.Choose(up.Model, shift.Money, shift.MeltsByOutlet, shift.PeakOverloadByOutlet);
                        if (pick < 0) { _shopDone = true; _doneAt = Time.realtimeSinceStartup; Debug.Log($"[ShiftBot] shopping done: wallet {shift.Money}, levels {up.Model.Describe()}"); }
                        else
                        {
                            PurchaseResult r = up.HostTryBuy(pick);
                            Debug.Log($"[ShiftBot] buys {UpgradeId.Name(pick)}: {r}, wallet {shift.Money}");
                            if (r != PurchaseResult.Ok) { _shopDone = true; _doneAt = Time.realtimeSinceStartup; }
                        }
                    }
                    if (_shopDone && Time.realtimeSinceStartup - _doneAt > 2.5f) { shift.HostAnotherShift(); }   // the shop page's "Another shift" button
                    return false;
                }
                if (since > 6f)
                {
                    shift.HostAnotherShift();   // the summary screen's "Another shift" button
                    return false;
                }
            }
            if (!_autostart || state != ShiftState.Lobby) { return false; }

            _wait += dt;
            if (_wait < _lobbyWait) { return false; }   // let the others arrive and the generator get going
            ShiftClipboard clipboard = Object.FindFirstObjectByType<ShiftClipboard>();
            if (clipboard == null) { return false; }
            // 1.3 m from the clipboard on the bot's side; when the generator hides it from there, the next side round (90 degrees on)
            if (float.IsNaN(_side))
            {
                Vector3 away = me.transform.position - clipboard.transform.position;
                _side = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            }
            Vector3 stand = clipboard.transform.position + Quaternion.Euler(0f, _side, 0f) * Vector3.forward * 1.3f;
            stand.y = 0f;
            if (Time.realtimeSinceStartup > _nextLog)
            {
                _nextLog = Time.realtimeSinceStartup + 3f;
                Debug.Log($"[ShiftBot] to clipboard: {Vector3.Distance(me.transform.position, stand):F1} m from the stand point at {me.transform.position:F1}, focus {(InteractionFocus.Current != null ? InteractionFocus.Current.GetType().Name : "none")}");
            }
            bool there = BotBrain.Walk(me, stand, ref f, dt, 0.6f);
            // ponytail: no path finding; walking into something just sidesteps for a second (enough for the generator, crates and posts)
            float dist = Vector3.Distance(me.transform.position, stand);
            if (there || dist < _bestDist - 0.1f) { _bestDist = dist; _stuckFor = 0f; }
            else if ((_stuckFor += dt) > 2f)
            {
                _sidestep = 1f;
                _stuckFor = 0f;
                _bestDist = dist;
                // wedged for good (on a crate, between the generator and a post): a bot owns its movement and may put itself at the stand point
                if (++_sidesteps >= 3)
                {
                    _sidesteps = 0;
                    _sidestep = 0f;
                    Vector3 to = clipboard.transform.position - stand;
                    me.Teleport(stand, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                    Debug.Log($"[ShiftBot] wedged at {me.transform.position:F1}: put itself at the clipboard");
                }
            }
            if (_sidestep > 0f && !there) { _sidestep -= dt; f.Move = new Vector2(1f, 0.2f); return true; }
            if (there && BotBrain.AimAt(me, clipboard.transform.position, ref f, dt) < 6f)
            {
                if (InteractionFocus.Current is ShiftClipboard) { f.Interact = true; _blindFor = 0f; }
                else if ((_blindFor += dt) > 2f)
                {
                    _blindFor = 0f;
                    _side += 90f;
                    _bestDist = float.MaxValue;
                    Debug.Log("[ShiftBot] cannot see the clipboard from here: tries the next side");
                }
            }
            return true;
        }
    }
}
