# Changelog

All notable changes to this plugin are written here. The project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.1.2] - 2026-11-12

### Changed

- The paid-order ledger records an order with one conditional write (`IPluginStoreAdvanced.SetIfAbsentAsync`) when the host supports it, so two callbacks for one order at the same instant cannot both record it. A host without that capability keeps the read and write path. No other behaviour changes.
- Adopted `Hostpanel.Sdk` 3.7.0 (pinned to `[3.7.0]`).

## [0.1.1] - 2026-11-12

### Changed

- The marketplace cover now shows the official Telcell wordmark from telcell.am, unaltered, in place of the neutral placeholder. The plugin icon was already the official Telcell app icon and is unchanged.
- `PluginListingTests` pins the cover and every screenshot at 1600 by 1000 pixels.

## [0.1.0] - 2026-11-11

### Added

- Marketplace listing: three screenshots (a branded hero with the official logo, the settings screen and the invoice payment screen) in `screenshots/`, shipped in the package next to the cover. The editable sources are in `design/`. Only generic example data is shown.
- The manifest is complete for the marketplace: `minHostVersion` 0.4.0 (the host range), `permissions` (an empty list: the plugin needs no process, raw socket, reflection emit, native or file system access), `license` (Proprietary), `documentationUrl` and `supportUrl`. `ReleaseMetadataTests` pins these members.
- `CHANGELOG.md` is shipped inside the signed package, so the marketplace reads the release notes of each version from its `## [x.y.z]` section. The release workflow stops when the tagged version has no such section of at least 10 characters, and `ReleaseMetadataTests` checks the same in the tests.
- Telcell Wallet payment gateway plugin for Hostpanel, plugin id `telcell`, built against `Hostpanel.Sdk` `[3.4.0]` with a version 2 manifest that carries a `changelog`.
- Typed settings: shop id (`SHOP_ID`), shop key (`SHOP_KEY`, stored as a secret), invoice validity (`VALID_DAYS`, 1 to 30, default 1), payment page language (`LANGUAGE`, `am`, `en` or `ru`) and test mode (`TEST_MODE`). Texts in English, Russian and Armenian.
- Invoice form (`issuer`, `action=PostInvoice`, `currency`, `price`, `product`, `issuer_id`, `valid_days`, `lang`, `security_code`) to the production or test Telcell invoice address, returned as a query URL because the SDK redirect is a plain address.
- The `/result` callback through `IPluginEndpoints`: callback area only, constant time checksum check, dram only, base64 order number, amount compared with the order, an idempotent paid ledger in the plugin data store, plain text `OK`.
- Refunds are not supported and say so.
- Tests: checksum and security code golden vectors, base64, amount, form, callback cases, ledger, order book, layer rules, manifest and listing.
- The plugin icon is the official Telcell app icon published on telcell.am (a 192 by 192 PNG), and the cover screenshots show the official Telcell wordmark.
- Not yet verified against Telcell's official merchant specification. See the README, "Open points".
