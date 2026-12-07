# Generic GSE geometry recognition fix — 2026-12-07

Status: source fix, regression tests and independent review complete. Uncommitted and unreleased. No simulator deployment, plugin build, commit, push or release was performed. Test packages and the C# test harness were built only under `/Users/wahltho/dev`; temporary copies are removed after evidence retention.

## Confirmed cause and exact customer reproduction

The published GSE 0.2.2 runtime and standalone installer identify an aircraft by the hash of its entire ACF. An unrelated change therefore disables GSE before geometry validation.

Applying the published CPDLC 1.3.3 `LevelUp.upper-du-atc.json` replacement to the verified original S1.51C `737_60NG.acf` changes 5,822,129 bytes to 5,822,589 bytes and produces SHA-256 `aea0864e3524a4caa8af46098006116784e5c7272679bbf6992ea0301ec02fc0`. This is exactly the ACF hash and size in Flightsimmer1967's diagnostic, rather than a presumed installation history. The old installer rejects this file; the fixed installer accepts the same bytes without writing any files. The reported `ACF_UNSUPPORTED` runtime error follows the same whole-file gate.

The separate rejection of a local 0.2.0-preview.4 manifest is intentional MTK release provenance enforcement. It has not been bypassed or changed.

## Owning chain and final change

| Surface | Contract and outcome |
| --- | --- |
| Input/profile selection | Select by aircraft filename, known service-point geometry, unique active fuselage attachment and hash-verified corresponding door mesh. Whole ACF hashes remain reference provenance. |
| Critical ACF parsing | Parse property lines locally, including empty or malformed values, so critical duplicates cannot disappear. Reject missing/duplicate/nonfinite critical values. Unrelated properties and instrument content are not identity. |
| Attachment | Require an unambiguous finite positive integer `_obja/count`, an active index below that count, and equivalent attachment properties. Reindexing unrelated objects is supported. |
| Runtime consumer | Read current finite CG references, select the compatible profile, retain local Laminar asset checks and native-GSE conflict checks. No ACF writes. |
| Reload/lifecycle | `flight_start` re-reads ACF/mesh inputs and clears cached verification; existing resource close/restart/unload and pre-physics instance management are retained. |
| Standalone install/update/check | Same geometry contract as Lua. Existing ownership, scope checks, backup inventory and transaction logic remain. |
| Standalone verify/uninstall/recovery | Existing owner and original-backup chains remain authoritative. Uninstall remains available after later ACF geometry changes and preserves those changes. |
| MTK install/update/repair/restore | Existing declarative copy/retirement operations, qualified source enforcement, managed scopes and backup logic are unchanged. Existing preceding payload hashes were already in the upgrade allowlist. |

Scope is the GSE runtime, standalone recognition, explanatory README and regression tests in `Zibo Mod/Documentation/levelup_gse_patch`, with corresponding changes in the publication export `X-Plane-LevelUp-GSE-Patch`. The export already contained later standalone ownership wrappers and packaging differences; these were preserved. Runtime recognition and installer recognition blocks agree between the copies. The canonical folder's pre-existing untracked source files were retained; this task did not stage or commit them. No MTK production source, catalog, CPDLC source or C++ port files were edited.

## Validation

All final checks passed; raw compact logs and hashes are in [the receipt directory](validation/gse-geometry-2026-12-07/receipts.json). Its `source_sha256` and `test_sources_sha256` mappings use the publication export as their explicit hash basis. Separate `canonical_source_sha256` and `canonical_test_sources_sha256` mappings record the canonical copy, including the pre-existing installer/test differences.

| Check | Evidence |
| --- | --- |
| Python suites | 26 export tests and 23 canonical tests, including rollback/recovery, owner conflicts, unsafe paths, modified targets and preserving ACF edits through update/verify/uninstall. |
| Geometry contract | All 15 registered reference profiles; independent edits, dynamic CG, active reindexing, missing/duplicate/malformed/nonfinite critical fields and invalid attachment count/index. |
| Lua numeric/SDK paths | Existing five-variant height/slope/contact checks and Windows drive/UNC, macOS and Linux path tests pass. |
| Stair assets | Existing fallback stair asset validator passes; model calibration/assets unchanged. |
| Real profile fixtures | Hash-verified original S1.51C and S1.50A ACF/mesh pairs for all five variants. Also original S1.50 ACFs with known compatible S1.51C meshes. Positive cross-release compatibility and changed-geometry/changed-mesh negative cases exercise the packaged installer and actual XLua loader. |
| Packaged standalone lifecycle | Fresh install plus real 0.2.0, 0.2.1 and 0.2.2 upgrades, repeat/verify, installed Lua runtime and byte-identical restore for all five variants. Independent ACF edits survive. |
| Complete native GSE scope | All twelve verified original native GSE files retire and return byte-identically; changed/unknown originals are rejected without writes. Every file in the trimmed scratch aircraft is hashed before/after restore. |
| MTK engine matrix | All five variants: fresh install, repeat/update, Repair, foreign owner marker rejection, Restore; three real historical package upgrades (.0/.1/.2), payload equality, repeat, installed-runtime restart/unload and Restore. Full original native GSE scope and modified-original rejection also pass. |
| Other patches and customizations | Actual prepared modules version-info, VNAV, FANS/CDU, tablet calculator, W&B, auto-jetway, VREF, 27K/SFP, intentional fixes, Lua timer plus published CPDLC 1.3.3 are installed. File hashes, user edits, all preceding backup hashes and other ContentComponents owner/restore records remain unchanged across GSE operations. |
| Customer regression | Original ACF plus the public CPDLC replacement produces the customer's exact hash. Published GSE rejects; fixed candidate accepts without changes. |
| Independent review | Separate read-only reviewer examined final source/test diffs, all final logs and source freeze hashes. Two attachment/parser edge findings were resolved and re-reviewed. Final GO, no open P0/P1/P2 in scope. |

## Fidelity and remaining boundaries

The MTK lifecycle runner uses the same explicit schema-2 ownership fixture approach as MTK's `OwnershipTestCatalog`, with the real ownership policies and planner/engine. Its copied historical other-patch group excludes GSE and is bound to the fixture's actual source membership; CPDLC uses the official router's hash-verified LevelUp product manifest. This checks component mutation, ownership and backup behavior, not current app group release qualification. A separate check against the unchanged published schema-3 catalog confirms rejection of the unreleased local package with `Use the catalog group to install qualified patches. A local manifest is not release provenance.` No production gate was weakened.

Aircraft test trees are trimmed fixtures, not complete upstream aircraft images. The S1.50 round does not establish the original S1.50 mesh pair: its ACF is tested with the known compatible S1.51C mesh. The 15-profile contract additionally checks all registered numeric/reference definitions. Historical package tests create their state through the current MTK engine; they do not prove every older toolkit state-schema migration.

The actual XLua namespace/loader is executed, but native SDK object/instance/terrain calls are mocked. No X-Plane visual or physical geometry acceptance is claimed. Existing positioning, load and terrain simulator acceptance remains open. Actual update catalog qualification and a new release version remain a later authorized release step; local test ZIPs retained the existing 0.2.2 label and were not published.

## Reproduction pointers

Run Python discovery in either GSE source tree with a scratch `TMPDIR` under `/Users/wahltho/dev` and `PYTHONDONTWRITEBYTECODE=1`. Lua tests are `tests/geometry_contract.lua`, `tests/runtime.lua`, `tests/sdk_paths.lua` and `tests/lifecycle.lua`. The existing profile, ZIP, full-aircraft restore and MTK Smoke harnesses contain the integration assertions; provide explicit disposable references and ownership catalog via their arguments/environment. The test-source hashes and final logs make the reviewed snapshot inspectable without keeping copied aircraft, ZIPs or binaries.
