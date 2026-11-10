# Changelog

All notable changes to this plugin are written here. The project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Marketplace listing: three screenshots (a branded hero with the official logo, the settings screen and the invoice payment screen) in `screenshots/`, shipped in the package next to the cover. The editable sources are in `design/`. Only generic example data is shown.

## [0.1.0] - unreleased

### Added

- Telcell Wallet payment gateway plugin for Hostpanel, plugin id `telcell`, built against `Hostpanel.Sdk` `[3.4.0]` with a version 2 manifest that carries a `changelog`.
- Typed settings: shop id (`SHOP_ID`), shop key (`SHOP_KEY`, stored as a secret), invoice validity (`VALID_DAYS`, 1 to 30, default 1), payment page language (`LANGUAGE`, `am`, `en` or `ru`) and test mode (`TEST_MODE`). Texts in English, Russian and Armenian.
- Invoice form (`issuer`, `action=PostInvoice`, `currency`, `price`, `product`, `issuer_id`, `valid_days`, `lang`, `security_code`) to the production or test Telcell invoice address, returned as a query URL because the SDK redirect is a plain address.
- The `/result` callback through `IPluginEndpoints`: callback area only, constant time checksum check, dram only, base64 order number, amount compared with the order, an idempotent paid ledger in the plugin data store, plain text `OK`.
- Refunds are not supported and say so.
- Tests: checksum and security code golden vectors, base64, amount, form, callback cases, ledger, order book, layer rules, manifest and listing.
- The plugin icon is the official Telcell app icon published on telcell.am (a 192 by 192 PNG), and the cover screenshots show the official Telcell wordmark.
- Not yet verified against Telcell's official merchant specification. See the README, "Open points".
