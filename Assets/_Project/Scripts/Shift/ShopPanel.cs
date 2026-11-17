using System.Globalization;
using PowerCutCrew.Economy;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// The upgrade shop (the page after the summary): the session wallet and a card for every upgrade. Everybody sees it and it updates live as the host buys; only the host can press
    /// anything ("Host is shopping" for the others). The host goes back to the summary or on to "Another shift". Keyboard and gamepad move between the cards (Unity UI navigation).
    /// </summary>
    public class ShopPanel : MonoBehaviour
    {
        [SerializeField] private LocalizedRtlText _wallet;
        [SerializeField] private LocalizedRtlText _hint;
        [SerializeField] private ShopCard[] _cards;
        [SerializeField] private GameObject _hostRow;
        [SerializeField] private Button _backButton;
        [SerializeField] private Button _againButton;

        private ShiftNet _shift;
        private string _walletShown;
        private bool _selected;

        public ShopCard[] Cards => _cards;
        public string WalletShown => _walletShown;

        public void Bind(ShiftNet shift)
        {
            _shift = shift;
            if (_backButton != null) { _backButton.onClick.AddListener(() => { if (_shift.Upgrades != null) { _shift.Upgrades.HostSetShop(false); } }); }
            if (_againButton != null) { _againButton.onClick.AddListener(() => _shift.HostAnotherShift()); }
            foreach (ShopCard card in _cards)
            {
                ShopCard c = card;
                c.Button.onClick.AddListener(() =>
                {
                    Debug.Log($"[UI] buy clicked {UpgradeId.Name(c.Id)}");
                    if (_shift.Upgrades != null) { _shift.Upgrades.RequestBuy(c.Id); }
                });
            }
        }

        private void OnEnable()
        {
            _selected = false;
        }

        private void Update()
        {
            UpgradeNet up = _shift != null ? _shift.Upgrades : null;
            if (up == null || up.Model == null) { return; }
            bool host = _shift.IsServer;
            int money = _shift.Money;
            string wallet = money.ToString(CultureInfo.InvariantCulture);
            if (wallet != _walletShown)
            {
                _walletShown = wallet;
                _wallet.Format = text => string.Format(CultureInfo.InvariantCulture, text, wallet);
                _wallet.Refresh();
            }
            bool open = up.ShopOpen && _shift.State == ShiftState.Summary;
            foreach (ShopCard card in _cards) { card.Show(up.Model, money, host, open); }
            if (_hostRow != null && _hostRow.activeSelf != host) { _hostRow.SetActive(host); }
            if (_hint != null && _hint.gameObject.activeSelf == host) { _hint.gameObject.SetActive(!host); }
            // the first card the host can buy (or the back button) has the focus, so the keyboard or gamepad works at once
            if (host && !_selected && EventSystem.current != null)
            {
                _selected = true;
                GameObject first = _backButton != null ? _backButton.gameObject : null;
                foreach (ShopCard card in _cards)
                {
                    if (card.Button.interactable) { first = card.Button.gameObject; break; }
                }
                if (first != null) { EventSystem.current.SetSelectedGameObject(first); }
            }
        }
    }
}
