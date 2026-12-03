# قرارداد اتصال APIهای بیرونی مازندشت

تاریخ بررسی مستندات: 2026-11-29

## Provider Matrix

| Provider | URL | Auth | Unit | Update |
|---|---|---|---|---|
| NerkhAra | https://nerkhara.com/api/v1/latest.json | None | IRT (Toman) یا واحد خود ابزار | تقریباً 10 min |
| Tabloo | https://raw.githubusercontent.com/hidevs/tabloo/main/data/popular.json | None | IRT/واحد ثبت‌شده در رکورد | تقریباً 30 min |
| Frankfurter | https://api.frankfurter.dev/v2/rates?base=EUR&quotes=USD,GBP,IRR | None | واحد ISO quote؛ IRR یعنی ریال | وابسته به منبع مرجع |
| Custom | HTTPS URL owner-configured | Version 1: anonymous only | Owner mapping | Owner-configured |

## NerkhAra
مستندات: https://nerkhara.com/en/api/
- GET /api/v1/latest.json
- GET /api/v1/latest/{id}.json
- Root object contains items.
- Each item includes id، name.fa، unit، price، updated_utc و stale.
- IRT is Toman (not Rial).
- Attribute NerkhAra and link to the relevant source page.
- Market is Tehran free market; not Central Bank official rate.

## Tabloo
Repository: https://github.com/hidevs/tabloo
- Current popular: https://raw.githubusercontent.com/hidevs/tabloo/main/data/popular.json
- Latest in Toman: https://raw.githubusercontent.com/hidevs/tabloo/main/data/latest-toman.json
- Latest in Rial: https://raw.githubusercontent.com/hidevs/tabloo/main/data/latest.json
- Symbols: https://raw.githubusercontent.com/hidevs/tabloo/main/data/symbols.json
- History index: https://raw.githubusercontent.com/hidevs/tabloo/main/data/history/index.json
- Root data array، meta metadata.
- Quote fields include symbol، name_fa، price، currency، timestamp_tehran، checked_at، source و stale.
- Use canonical symbol، never display name as key.
- Data publisher uses third-party market source extraction؛ label source accordingly.

## Frankfurter v2
Docs: https://frankfurter.dev/
- GET /v2/rates?base=EUR&quotes=USD,GBP,IRR
- Returns a collection of quote rows (not the old v1 nested rates object).
- IRR is currently listed in the v2 currency catalogue.
- Provider/date coverage may vary؛ handle missing quote and HTTP 422 without fallback to invented value.
- Official reference blend، not Iran free-market quote.
- Keep quote currency as IRR؛ if display in toman is later required، divide by 10 and explicitly label it as a unit conversion.

## Resilience contract
- HTTPS only.
- 10-second connection/read timeout (configurable within safe upper limit).
- Max response body 2 MB for dashboard JSON.
- User-Agent identifies MAZANDASHT.
- HTTP status validated؛ 429 receives backoff.
- JSON schema checked before reading values.
- No retry loop on every page flip.
- Cache records provider، symbol، raw value، unit، source timestamp، fetched timestamp، stale flag، parse status.
- Offline cache is labelled as old snapshot.
- No API key in Git، plain text logs، or UI telemetry.
- Custom provider v1 is anonymous HTTPS only؛ authentication/header secrets require a separate encrypted secret-store feature.
