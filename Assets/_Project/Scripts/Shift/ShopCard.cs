using System.Globalization;
using PowerCutCrew.Economy;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// One upgrade in the shop: icon, name, level pips, what the next level gives, and the buy button with the price (or "Maxed", "Locked", "Can't afford").
    /// Everybody sees the card; only the host's button works. It only shows what it is told (<see cref="Show"/>).
    /// </summary>
    public class ShopCard : MonoBehaviour
    {
        [SerializeField] private int _upgradeId;
        [SerializeField] private Image _background;
        [SerializeField] private Image _icon;
        [SerializeField] private LocalizedRtlText _name;
        [SerializeField] private LocalizedRtlText _effect;
        [SerializeField] private Image[] _pips;
        [SerializeField] private Button _button;
        [SerializeField] private LocalizedRtlText _buttonText;

        private static readonly Color Lamp = new Color32(0xFF, 0xC9, 0x3C, 0xFF);
        private static readonly Color PipOff = new Color(1f, 1f, 1f, 0.18f);

        private string _nameShown, _effectShown, _buttonShown;
        private int _levelShown = -1;

        public int Id => _upgradeId;
        public Button Button => _button;
        public PurchaseResult State { get; private set; }
        public string ButtonKey => _buttonShown;

        public void Bind(int id)
        {
            _upgradeId = id;
        }

        private static string N(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>Show the card for the current levels and money. <paramref name="isHost"/>: only then can the button be pressed.</summary>
        public void Show(UpgradeModel model, int money, bool isHost)
        {
            int id = _upgradeId;
            int level = model.Level(id);
            int max = model.MaxLevel(id);
            State = model.Check(id, money);
            string name = UpgradeId.IsCable(id) ? "up.name.cable" : "up.name." + UpgradeId.Name(id);
            string cableNumber = UpgradeId.IsCable(id) ? (UpgradeId.CableOutlet(id) + 1).ToString(CultureInfo.InvariantCulture) : null;
            if (name != _nameShown)
            {
                _nameShown = name;
                _name.SetKey(name);
                _name.Format = cableNumber != null ? (System.Func<string, string>)(text => string.Format(CultureInfo.InvariantCulture, text, cableNumber)) : null;
                _name.Refresh();
            }
            bool maxed = State == PurchaseResult.MaxLevel;
            string effectKey = (maxed ? "up.now." : "up.effect.") + (UpgradeId.IsCable(id) ? "cable" : UpgradeId.Name(id));
            string a = N(model.ValueAt(id, level)), b = N(model.ValueAt(id, level + 1));
            string effectState = effectKey + "|" + a + "|" + b;
            if (effectState != _effectShown)
            {
                _effectShown = effectState;
                _effect.SetKey(effectKey);
                _effect.Format = text => string.Format(CultureInfo.InvariantCulture, text, a, b);
                _effect.Refresh();
            }
            if (level != _levelShown)
            {
                _levelShown = level;
                for (int i = 0; i < _pips.Length; i++) { _pips[i].color = i < level ? Lamp : PipOff; _pips[i].gameObject.SetActive(i < max); }
            }

            string key;
            string price = N(model.NextPrice(id));
            switch (State)
            {
                case PurchaseResult.Ok: key = "up.buy"; break;
                case PurchaseResult.NotEnoughMoney: key = "up.cant"; break;
                case PurchaseResult.MaxLevel: key = "up.maxed"; break;
                case PurchaseResult.Locked: key = "up.locked"; break;
                default: key = "up.maxed"; break;
            }
            string buttonState = key + "|" + price + "|" + (UpgradeId.IsCable(id) ? (UpgradeId.CableOutlet(id) + 1).ToString(CultureInfo.InvariantCulture) : "");
            if (buttonState != _buttonShown)
            {
                _buttonShown = buttonState;
                _buttonText.SetKey(key);
                string outlet = (UpgradeId.IsCable(id) ? UpgradeId.CableOutlet(id) + 1 : 0).ToString(CultureInfo.InvariantCulture);
                _buttonText.Format = text => string.Format(CultureInfo.InvariantCulture, text, key == "up.locked" ? outlet : price);
                _buttonText.Refresh();
            }
            _button.interactable = isHost && State == PurchaseResult.Ok;
            if (_background != null)
            {
                _background.color = State == PurchaseResult.Ok ? new Color(0.14f, 0.2f, 0.4f, 1f) : (maxed ? new Color(0.12f, 0.22f, 0.2f, 1f) : new Color(0.1f, 0.12f, 0.26f, 1f));
            }
        }
    }
}
