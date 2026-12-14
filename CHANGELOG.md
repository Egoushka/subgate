# Changelog

## [0.1.2](https://github.com/Egoushka/subgate/compare/v0.1.1...v0.1.2) (2026-12-14)


### Performance Improvements

* **build:** skip analyzers in dev builds, keep them in the gate ([#50](https://github.com/Egoushka/subgate/issues/50)) ([0a5ea34](https://github.com/Egoushka/subgate/commit/0a5ea34481dd508ca730446e5ef678b4406e44ec))

## [0.1.1](https://github.com/Egoushka/subgate/compare/v0.1.0...v0.1.1) (2026-12-08)


### Features

* **subgate:** doctor command and clean-install outsider check ([#48](https://github.com/Egoushka/subgate/issues/48)) ([7f51ae3](https://github.com/Egoushka/subgate/commit/7f51ae3cff8cbe1e44fdef4a28193e41ab31754f))


### Bug Fixes

* readme manifest to .github/readme/readme.toml, GitHub showed it as the README ([#43](https://github.com/Egoushka/subgate/issues/43)) ([9350bd0](https://github.com/Egoushka/subgate/commit/9350bd0de6b9f7748233a4139edc5db819fa750e))

## 0.1.0 (2026-11-15)


### Features

* **anthropic:** add provider parsers for rate_limit_event, /usage, status line, run result ([#9](https://github.com/Egoushka/subgate/issues/9)) ([ce5705b](https://github.com/Egoushka/subgate/commit/ce5705bea48b9410f4a3180f617b19db166028fe))
* **api:** GET /v1/status/{consumer} and lease release for clients ([#21](https://github.com/Egoushka/subgate/issues/21)) ([7272ef4](https://github.com/Egoushka/subgate/commit/7272ef434a02dd8d936a553cf6a53dede01e17f3))
* **cli:** run, statusline, sample and token commands ([#17](https://github.com/Egoushka/subgate/issues/17)) ([7319b5f](https://github.com/Egoushka/subgate/commit/7319b5ffab217dd7f7825c0b88863fa822786703))
* **cli:** subgate --healthcheck for the chiseled image ([#22](https://github.com/Egoushka/subgate/issues/22)) ([#23](https://github.com/Egoushka/subgate/issues/23)) ([7be0074](https://github.com/Egoushka/subgate/commit/7be00743691c09caf5b36d86867a4938c6ab9a9f))
* config loader and SQLite-backed ledger over Switchknife.Pace ([#15](https://github.com/Egoushka/subgate/issues/15)) ([4c9213c](https://github.com/Egoushka/subgate/commit/4c9213cd42eaca22a9e52da445681101dac899de))
* serve API, metrics and example config ([#16](https://github.com/Egoushka/subgate/issues/16)) ([f2d8c41](https://github.com/Egoushka/subgate/commit/f2d8c410528ac6c10e6ae70d564fd60b1ca7a0ca))
