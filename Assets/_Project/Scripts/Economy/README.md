# PowerCutCrew.Economy

The session wallet and the upgrade shop. May reference `Core` (and `Net` for the network object); `Shift` and `Editor` reference it, the systems that use the levels do not.

- `Wallet` (plain C#): the crew's money for the session, host only; never negative.
- `UpgradeModel` (plain C#, unit tested): the eight upgrades (outlets, rating, tank, fan, one cable per outlet), their levels, prices, prerequisites (a cable needs its outlet) and what the levels come to (`OutletCount`, `RatedAmps`, `TankCapacity`, `CoolingFactor`, `CableAmps(outlet)`). `PurchaseResult` says why a purchase failed.
- `BotShopPolicy` (plain C#): what a shopping bot buys: the cable that melted or was overloaded most, then rating, tank, outlets, fan, the other cables.
- `UpgradeNet` (thin): the host owns the wallet and the levels; the levels travel as one small NetworkVariable (a byte per upgrade) and every machine keeps its own `UpgradeModel` filled from it. Purchases are requests (`RequestBuy`): only the host buys, a client's request comes back refused (`NotTheHost`). It implements `Core.IUpgradeLevels` and registers itself as `UpgradeLevels.Current`, which is how the generator, the cables and the reel tags read the levels.
- `UpgradeVerify`: `-verify` compares every level and whether the shop is open.
- All numbers: `UpgradeTuning` (`Config/Resources/UpgradeTuning.asset`).
