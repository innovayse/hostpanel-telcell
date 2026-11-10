# Changelog

All notable changes to this plugin are written here. The project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.1.0] - unreleased

### Added

- Telcell Wallet payment gateway plugin for Hostpanel, plugin id `telcell`, built against `Hostpanel.Sdk` `[3.4.0]` with a version 2 manifest that carries a `changelog`.
- Typed settings: shop id (`SHOP_ID`), shop key (`SHOP_KEY`, stored as a secret), invoice validity (`VALID_DAYS`, 1 to 30, default 1), payment page language (`LANGUAGE`, `am`, `en` or `ru`) and test mode (`TEST_MODE`). Texts in English, Russian and Armenian.
- Invoice form (`issuer`, `action=PostInvoice`, `currency`, `price`, `product`, `issuer_id`, `valid_days`, `lang`, `security_code`) to the production or test Telcell invoice address, returned as a query URL because the SDK redirect is a plain address.
- The `/result` callback through `IPluginEndpoints`: callback area only, constant time checksum check, dram only, base64 order number, amount compared with the order, an idempotent paid ledger in the plugin data store, plain text `OK`.
- Refunds are not supported and say so.
- Tests: checksum and security code golden vectors, base64, amount, form, callback cases, ledger, order book, layer rules, manifest and listing.
- A neutral placeholder icon and cover, not the Telcell logo.
- Not yet verified against Telcell's official merchant specification. See the README, "Open points".
