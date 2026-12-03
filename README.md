# Hostpanel Telcell plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Telcell on the plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/telcell) |
[Discord](https://discord.gg/NfqTkyTgD)

**Where to get it.** This plugin has its own page on the [plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/telcell). **Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin that lets a [Hostpanel](https://github.com/innovayse/hostpanel) client pay an invoice from a
Telcell Wallet, published by Innovayse. It is an external plugin: a class library built against the published
[`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to `[3.19.0]`), shipped as a signed ZIP.
The manifest's `sdkVersion` of `1.0` is the plugin contract level the host checks, not the version of the SDK package.

Proprietary, all rights reserved by Innovayse. See `LICENSE`.

> **Status: skeleton, not released.** The wire format follows the best known open source reading of Telcell's merchant
> API. It must be checked against Telcell's official merchant specification and the Telcell test environment before
> any release. See "Open points" below.

## What it does

1. **Start.** `CreatePaymentAsync` records the order in the host's plugin data store (the amount asked for, kept for 30
   days when the store can expire values) and returns a form post session: the host renders the Telcell invoice form
   and the payer's browser posts it to Telcell. Starting an order that is already paid is refused. The form carries `issuer` (shop id), `action=PostInvoice`, `currency` (the dram sign, U+058F),
   `price` (main units, `1500.00`), `product` (base64 of the description), `issuer_id` (base64 of the host's order
   number), `valid_days`, `lang` (`am`, `en` or `ru`) and `security_code`. Telcell settles in Armenian dram only, so the
   plugin accepts currency `051`. Production posts to `https://telcellmoney.am/invoices`, test mode to
   `https://telcellmoney.am/proto_test2/invoices`; no setting can name another host.
2. **Callback.** Telcell posts `buyer`, `currency`, `sum`, `description`, `valid_days`, `issuer_id`, `checksum` and an
   optional `info` to the plugin's `/result` callback. The plugin refuses any call that is not a callback, recomputes the
   checksum and compares it in constant time, requires the dram, decodes `issuer_id`, compares `sum` with the amount
   asked for when the plugin started the order (read from the store, so every instance and every restart
   compares it), records the payment in the host's plugin data store, drops the record of the amount asked and answers
   plain text `OK`. When this callback is the first to record the payment and the host offers
   `IPluginHostPaymentApi`, the plugin also asks the host to read the order now (`RequestOrderReadAsync`); the host reads
   the status itself and decides, nothing is settled from the callback, and a host that fails the request changes
   nothing in the answer. A repeated callback with the same sum is answered `OK` again; another sum for a recorded order is
   refused.
3. **Status.** `GetStatusAsync` reads the paid record from the same store, so every instance and every restart agrees. It
   reports `Paid` (amount and currency `051`, no transaction id, because the callback carries none) after a verified
   callback, otherwise `Pending`. It never reports `Declined`, because the callback carries no decline and an order
   with no recorded payment must not be read as failed.
4. **Refund.** Not supported: `RefundAsync` throws `NotSupportedException`. Refund through Telcell.

The plugin needs a host that serves form post sessions (Hostpanel 0.12.0 or later, plugin SDK 3.19.0). It declares no
`externalOrigins`: the SDK documents them as the origins a plugin's own pages may load or link to, and the host renders
the form of a form post session itself, needing only an absolute https action.

Each formula lives in one class, so a correction after the spec review touches one place:

- `TelcellSecurityCode`: lower case hex `md5(shopKey + shopId + currency + price + product + issuer_id + valid_days)`,
  no separator, `product` and `issuer_id` as the base64 values sent.
- `TelcellChecksum`: upper case hex `md5(shopKey+shopId+buyer+currency+sum+description+valid_days+issuer_id[+info])`
  joined with a literal `+`, over the values exactly as received.
- `TelcellBase64`: standard base64 of the UTF-8 bytes.

## Settings

| Key | Type | Required | Meaning |
|---|---|---|---|
| `SHOP_ID` | text | yes | Shop id issued by Telcell, sent as `issuer`. |
| `SHOP_KEY` | secret | yes | Shop key. Signs the invoice and verifies callbacks; never sent to Telcell. |
| `VALID_DAYS` | number | no | Days the invoice stays payable, 1 to 30. Default `1`. |
| `LANGUAGE` | select | no | `am`, `en` or `ru`. Used when the payer's language is unknown. Default `am`. |
| `TEST_MODE` | boolean | no | Sends payers to the Telcell test form. Default off. |

Texts are in English, Russian and Armenian in `plugin.json`. The callback address to register with Telcell is the
plugin's `/result` callback route on the host.

## Open points

To confirm against Telcell's official merchant specification and test environment, with real test credentials:

- **Form post.** The invoice form is posted by the browser to the address of the session, with the fields listed above.
  Confirm with Telcell that the form accepts exactly these fields from a browser post.
- **Formulas and encodings.** The security code and checksum formulas above, the field order, the hex letter case
  (the plugin sends lower case and accepts either case back), the currency as the UTF-8 dram sign, and base64 of UTF-8.
- **Amount format.** `price` is sent as `1500.00`; whether Telcell wants whole drams, and the exact `sum` format in the
  callback (the checksum is computed over `sum` as received, the amount is parsed leniently).
- **Callback content.** Whether `description` is echoed base64 encoded, whether `info` is ever sent, whether the
  currency comes back as the sign or `AMD` (both are accepted), and the exact refusal body Telcell expects (anything
  other than `OK` is a refusal here). The callback carries no transaction id, so idempotency is by order and amount.
- **Return pages.** The form sends no return address; success and failure pages are presumably configured with
  Telcell.
- **State.** The plugin asks the host for its data store in its constructor and keeps all state there: one key per
  payment that was started and is not confirmed yet (the amount asked for) and one key per reported payment, both found
  by a digest of the order number. A restart forgets nothing and several host instances agree. A host whose store can
  expire values removes an abandoned start after 30 days; a host without that capability keeps it until the order is
  started again or confirmed. Reported payments are never removed, so they count against the store's key quota. A
  validly signed callback for an order with no record (started before this version, or expired) is accepted on the
  checksum and the ledger.
- **Limits.** The order number is limited to 64 characters, the description to 255, the validity to 30 days; none is a
  documented Telcell limit.
- **Payer phone as `buyer` (not built).** The SDK can pass the payer's phone number on the payment instruction, and the
  invoice form could carry it as `buyer`. It is not built because it is unconfirmed whether the invoice form accepts
  `buyer`, in which number format, and whether `security_code` must cover it. Build it only after Telcell's
  specification confirms all three.
- **Not available from the public documents.** No invoice status call, refund or cancel call, and no payer phone field
  (`buyer`) is known, so none is used. If Telcell documents them, the status can report `Declined` when an invoice
  expires and the refund can be supported.

## Install

1. Download the signed ZIP from the plugin page on the [plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/telcell) and check it against the `.sha256` file.
2. Add the public key of the release to the host (`PluginSigning__OperatorKeys__0__KeyId` and `__PublicKey`), or the package is
   refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin, upload the ZIP and restart when asked.
4. Open Integrations, configure Telcell Wallet and enable it.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.Telcell.sln
dotnet build Innovayse.Hostpanel.Plugins.Telcell.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.Telcell.sln -c Release
```

The tests cover the checksum and security code golden vectors, base64, amount conversion, the form, the callback
processor (valid, bad checksum, wrong sum, unknown order, duplicate, missing fields, currency), the form post session,
restart and second instance status, the ledger, the order book, the layer rules, the manifest (settings, locales, entry point, changelog) and the marketplace listing. They use no
network and no Telcell credentials.

Documentation of private and internal members, like the rest of `rules/documentation.md`, is enforced by review and by
the rules, not by the build: the build fails on a missing summary of a public member (`CS1591`) and on a missing brace,
nothing more.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Telcell/
  Domain/            amount, checksum, security code, base64, invoice URL, language codes, form fields and body, order and paid records, enums
  Application/       TelcellPaymentGateway (the entry point), TelcellCallbackProcessor, Interfaces/ (ITelcellOrderBook, ITelcellPaidLedger)
  Infrastructure/    Storage/ (TelcellOrderBook and TelcellPaidLedger over the plugin data store, TelcellStoreKeys, TelcellStoreCodec), Configuration/TelcellConfigKeys
  plugin.json        the manifest shipped in the package
  assets/icon.png    the plugin icon named by "icon" in plugin.json (the official Telcell app icon from telcell.am, a 192 by 192 PNG)
screenshots/telcell-cover.webp   the marketplace cover with the official Telcell wordmark (WebP, 1600 by 1000, at most 2 MiB), shipped in the package
design/telcell-cover.svg         the editable source of the cover image (not packaged)
tests/Innovayse.Hostpanel.Plugins.Telcell.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                           the house rules for this repository (start with rules/README.md)
.github/workflows/                               ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`.

## Brand assets

The plugin icon, the cover and the screenshots show the official Telcell marks, unaltered, taken from telcell.am: the wordmark at `https://telcell.am/assets/img/logo.svg` and the app icon at `https://telcell.am/assets/img/fav/android-icon-192x192.png`. Telcell owns the marks. They identify the payment method only and imply no endorsement.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.

1. Raise `<Version>` in `src/Innovayse.Hostpanel.Plugins.Telcell/Innovayse.Hostpanel.Plugins.Telcell.csproj` and `version` in
   `plugin.json` to the same number, and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package, the marketplace shows that section as the release notes, and the release stops without it.
2. Merge to `main` once `ci.yml` (build with warnings as errors, tests, package check) is green.
3. Create the tag `vX.Y.Z` on the merged commit and push the tag. `release.yml` checks that the tagged commit is an
   ancestor of `origin/main`, that the tag, the project version and the manifest version agree, builds and tests, then waits for a reviewer to approve the `release` environment.
4. After approval it stages exactly `Innovayse.Hostpanel.Plugins.Telcell.dll`, `plugin.json`, `CHANGELOG.md`, `assets/icon.png` and the `screenshots/` images (no SDK or host assembly), signs the folder with the Hostpanel
   `PluginSigner`, zips it as `hostpanel-telcell-X.Y.Z.zip` and publishes a GitHub release with the zip and its SHA-256.
5. The `publish` job, in the same `release` environment, downloads that zip from the GitHub release, checks it against the
   `.sha256` file and uploads it to the plugin marketplace (`POST /v1/plugins/telcell/versions`).

One-time setup by the repository owner:

1. Generate a key outside any git working tree and keep it offline: in a Hostpanel checkout run
   `dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- keygen telcell.key`. Publish the printed public key
   and choose a key id.
2. Create the environment `release` (Settings, Environments) with required reviewers and deployment tags limited to `v*`.
   Add the environment secrets `PLUGIN_SIGNING_KEY` (the content of the key file) and `PLUGIN_SIGNING_KEY_ID`.
3. Add the repository variable `HOSTPANEL_SIGNER_REF`: the full commit SHA of the public Hostpanel repository the signer is
   built from. A commit, never a branch, so the tool that touches the key cannot change under a release.

**Marketplace upload.** Required configuration, by name only:

| Name | Kind | Where | Meaning |
|---|---|---|---|
| `HOSTPANEL_PLUGINS_API_KEY` | secret | `release` environment | Upload-only organization API key of the publisher, made in the marketplace publisher dashboard. |
| `HOSTPANEL_PLUGINS_API_URL` | variable | organization or repository | The https origin of the marketplace API: an `innovayse.com` subdomain (`https://<name>.innovayse.com`), without a path, port or user info. |

The `release` job refuses to start when either is missing or the URL is not an `innovayse.com` https origin, before anything
is signed or released, so publishing is never skipped silently. The key is read from the environment only and is never
printed. A re-run is safe: when the GitHub release for the tag already exists, the `plan` job skips building and signing,
and the `publish` job uploads the signed zip downloaded from that release, so the marketplace always gets the same bytes.
A `409 VERSION_ALREADY_PUBLISHED` counts as success only when the sha256 the marketplace reports for that version equals the
release asset's; a different package under the same version fails the job. A `201` whose version status is `InReview` is
reported as a warning and in the job summary: the version is stored but is not offered until a marketplace administrator
publishes it. Any other answer fails the job with the API's error type and detail, printed inside a stop-commands block so
server text cannot start a workflow command.

To retry only the upload for an existing release, run the `Release` workflow by hand (workflow_dispatch) from the tag ref
itself and enter the same tag as the `tag` input. It runs the `publish` job alone, in the `release` environment. The plugin id
`telcell` must already exist under the publisher in the marketplace.

A signature does not block a downgrade: to revoke a bad release, remove its public key from `PluginSigning:OperatorKeys`.
