# Changelog

All notable changes to this plugin are written here. The project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.5.0]

### Changed

- Built on Hostpanel.Sdk 3.19.0; minHostVersion 0.12.0.

## [0.4.0] - 2026-11-21

A minor release. It uses `IPluginHostPaymentApi` of `Hostpanel.Sdk` 3.11.0, which a host offers from 0.8.0, so `minHostVersion` stays 0.8.0 and the manifest needs no new capability.

### Added

- After a callback has recorded a payment for the first time, the plugin asks the host to read that order now (`RequestOrderReadAsync`), so the order is settled when Telcell reports it instead of at the next poll of the host. Telcell has no status call, so the callback is the only moment the host can learn of a payment early. The plugin settles nothing itself: the host reads the status and decides.
- The request is made only when the host offers it, only for the first recording of an order (a repeated callback and a refused one make no request), and a host that fails the request is logged as a warning and never changes the `OK` answer Telcell waits for.
- `TelcellCallbackResult.OrderNumber` carries the order number of a first recording, and the ledger tells a first recording from a repeat (`TelcellRecordOutcome`).

### Changed

- `ITelcellPaidLedger.TryRecordPaidAsync` is now `RecordPaidAsync` and answers a `TelcellRecordOutcome` (`Recorded`, `AlreadyRecorded` or `Refused`) instead of a boolean.

## [0.3.0] - 2026-11-21

A minor release. `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0, because the plugin uses `PluginMoney` and no longer overrides the old `RefundAsync` overload, whose default body exists only from SDK 3.11.0. The SDK moves from 3.7.0 to 3.11.0.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0.
- The `price` and `sum` texts are written and read with `PluginMoney` of the SDK, using the decimals of the dram, instead of a fixed factor of 100 and a two decimal format. The plugin keeps only the rule that a Telcell amount is positive. A `sum` such as `10.` or `.5`, which Telcell does not send, is now refused as not a plain decimal amount.
- The old `RefundAsync(string, long, CancellationToken)` override is removed. The refusal, with its pointer to the Telcell merchant cabinet, now sits on `RefundAsync(RefundInstruction, CancellationToken)`, the overload the host calls.

## [0.2.0] - 2026-11-20

### Added

- The test `Manifest_DeclaresNoExternalOrigins` pins that the manifest holds no `externalOrigins`. The SDK documents them as the origins a plugin's own pages may load or link to, and the host renders the invoice form of a form post session itself, so the manifest needs no entry for the form, the same as the Idram plugin.
- `PluginLocalesTests`: every text key of a setting exists in English, Russian and Armenian, and no locale holds a key nothing uses.

### Changed

- The invoice form is posted (issue 13). `CreatePaymentAsync` returns a form post session (`PaymentSession` with a `PaymentFormPost`), where it returned a GET address with the fields in a query string. The plugin now needs a host that serves form post sessions, so `minHostVersion` is 0.5.0.
- The plugin takes the host's data store in its constructor and keeps all state there. The amount asked for is recorded in the store when a payment starts (and removed when Telcell reports the payment, or after 30 days on a host whose store can expire values), so the amount check of the callback runs on every instance of the host and after every restart. `GetStatusAsync` reads the paid record from the store, so a paid order no longer stays `Pending` after a restart or on a second instance.
- `BuildRedirectForm` is now the internal `BuildFormPost` and returns the SDK's `PaymentFormPost`. `HandleCallbackAsync` no longer takes a store.
- Starting an order that is already paid is refused.
- The README no longer says the SDK cannot post a form, and the manifest changelog text no longer mentions SDK 3.4.0.

### Removed

- The static in-memory order book (`SharedBook`, the old `TelcellOrderBook`), `TelcellOrderState`, and `TelcellRedirectForm` with `ToQueryUrl`: nothing uses them any more.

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
