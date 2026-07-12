# Loanbook

A private credit portfolio manager: a loan book with real interest mechanics — day-count
conventions, fixed and floating (SOFR + spread) accrual, amortization schedules derived
from economic events, and a covenant compliance engine.

> Portfolio project. Built for depth over breadth: the domain core is pure, fully
> unit-tested, and independent of the web/persistence layers.

## Stack

- **API** — ASP.NET Core minimal APIs, EF Core + PostgreSQL (Npgsql)
- **Web** — React + TypeScript (Vite), TanStack Query
- **Tests** — xUnit; domain tests are table-driven, API tests run against
  Testcontainers-PostgreSQL via `WebApplicationFactory`

## Run it

```bash
docker compose up -d          # PostgreSQL 16
dotnet run --project src/Api  # API
cd web && npm install && npm run dev
```

## Domain conventions

- **Day-count**: ACT/360 (default for floating private credit), 30/360 US, ACT/365F.
  ACT/ACT ICMA is deliberately out of scope (bond-market convention).
- **Rounding**: all money is `decimal`. Accrued interest is rounded half-even (banker's
  rounding) to 2 dp at period boundaries; per-diem amounts are kept unrounded internally.
- **Currency**: USD only.
- **Schedules are computed, not stored.** Only economic facts are persisted (draws,
  paydowns, rate fixings, payments); schedules are pure functions of terms + facts.

## Architecture

Feature folders over layer onions; the domain core (`src/Api/Domain`) has zero
EF/HTTP dependencies. See `docs/adr/` for the decisions and their tradeoffs.

## Status

Work in progress — Phase 1 (domain core) under construction.
