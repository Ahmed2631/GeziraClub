# Gezira Sporting Club — Dining, Payments & Ad Revenue Platform

An ASP.NET Core 10.0 MVC multi-role hospitality, ordering, payment verification, analytics, and sponsorship management platform built for **Gezira Sporting Club (Zamalek, Cairo)**.

---

## Table of Contents

- [Tech Stack](#tech-stack)
- [Quick Start](#quick-start)
- [Portals & Key URLs](#portals--key-urls)
- [Demo Accounts & Seeded Data](#demo-accounts--seeded-data)
- [Features by User Level](#features-by-user-level)
  - [Level 1: Client (Club Member)](#level-1-client-club-member)
  - [Level 2: Restaurant / Cafe Admin](#level-2-restaurant--cafe-admin)
  - [Level 3: Club Admin](#level-3-club-admin)
- [Order Lifecycle, Payments & Revenue Rules](#order-lifecycle-payments--revenue-rules)
- [Security & Audit Architecture](#security--audit-architecture)
- [Database Schema & Migrations](#database-schema--migrations)
- [REST API & Odoo ERP Integration](#rest-api--odoo-erp-integration)
- [Project Structure](#project-structure)
- [Configuration (`appsettings.json`)](#configuration-appsettingsjson)

---

## Tech Stack

- **Runtime & Framework:** .NET 10.0 (`net10.0`), ASP.NET Core MVC & Web API
- **Database & ORM:** SQLite with Entity Framework Core 10 (`Microsoft.EntityFrameworkCore.Sqlite`, WAL mode enabled, automatic startup migrations)
- **Authentication:** ASP.NET Core Cookie Authentication (`GscDine.Auth.v2`) with custom PBKDF2-HMAC-SHA256 password hashing
- **Frontend:** Razor Views, Bootstrap 5.3, Bootstrap Icons, vanilla JS (`wwwroot/js/site.js`), responsive CSS (`wwwroot/css/site.css`)
- **Utilities & Docs:** `QRCoder` (printable club & venue QR codes), `Swashbuckle.AspNetCore` (Swagger UI in Development)

---

## Quick Start

```bash
dotnet restore
dotnet run
```

To run with the HTTPS profile:

```bash
dotnet run --launch-profile https
```

On first startup, the application automatically:
1. Resolves an external runtime data directory (`%LocalAppData%\GeziraClubDine` by default, configurable via `Storage:DataRoot`) so SQLite writes and file uploads never interrupt `dotnet watch`.
2. Applies all EF Core SQLite migrations.
3. Seeds 16 Cairo club restaurants & cafes (160 menu items), sample header/bottom banner ads, default editable banner labels, the hashed Club Admin account, hashed demo accounts for all 16 venues, and sample Digital Wallet / InstaPay receiving details.

---

## Portals & Key URLs

| Area | URL (`http` profile) | Access Level |
| :--- | :--- | :--- |
| **Client Dining Portal** | `http://localhost:5000/` | Public / Club Members |
| **Venue Menu & Checkout** | `http://localhost:5000/Menu/{id}` | Public / Club Members |
| **Client Order Tracking & Proof Re-upload** | `http://localhost:5000/Order/Track` | Client (Token Link or Order # + Phone) |
| **Unified Sign-In (Club & Venue)** | `http://localhost:5000/Account/Login` | Club Admin & Restaurant/Cafe Admin |
| **Venue Management Portal** | `http://localhost:5000/venue` | `RestaurantAdmin` (own venue only) |
| **Club Admin Dashboard** | `http://localhost:5000/admin/admin/club` | `ClubAdmin` |
| **Swagger API Explorer** | `http://localhost:5000/swagger` | Development Environment |

*(With the `https` profile, HTTPS is also served on `https://localhost:7150`.)*

---

## Demo Accounts & Seeded Data

All passwords are stored hashed in SQLite using PBKDF2-HMAC-SHA256.

### Club Admin
- **Email:** `admin@geziraclub.com`
- **Password:** `GscAdmin@2026` *(seeded on first run from `AdminAuth` in `appsettings.json`)*

### Seeded Restaurant / Cafe Accounts (16 Venues)
All 16 seeded venues share the demo password **`Venue@2026`** and include pre-seeded Digital Wallet and InstaPay details for immediate testing:

| Venue Name | Category | Venue Login Email |
| :--- | :--- | :--- |
| Nile Grill & Mashawi | Restaurant | `nilegrill@geziraclub.com` |
| Zamalek Trattoria | Restaurant | `zamalektrattoria@geziraclub.com` |
| El Gezira Seafood Pavilion | Restaurant | `seafoodpavilion@geziraclub.com` |
| Cairo Smash & Burger Co. | Restaurant | `cairosmash@geziraclub.com` |
| Qahwa & Croissant Zamalek | Cafe | `qahwacroissant@geziraclub.com` |
| Lotus Garden Tea & Cafe | Cafe | `lotusgarden@geziraclub.com` |
| Nile Breeze Juice & Acai Bar | Cafe | `nilebreeze@geziraclub.com` |
| Khedivial Coffee House | Cafe | `khedivial@geziraclub.com` |
| Nile Garden Grill | Restaurant | `nilegarden@geziraclub.com` |
| Lido Italian Kitchen | Restaurant | `lidoitalian@geziraclub.com` |
| Clubhouse Burger | Restaurant | `clubhouseburger@geziraclub.com` |
| Koshary El Nady | Restaurant | `kosharyelnady@geziraclub.com` |
| Lotus Cafe | Cafe | `lotuscafe@geziraclub.com` |
| Tennis Court Cafe | Cafe | `tenniscourt@geziraclub.com` |
| Palm Terrace | Cafe | `palmterrace@geziraclub.com` |
| Croquet Corner | Cafe | `croquetcorner@geziraclub.com` |

---

## Features by User Level

### Level 1: Client (Club Member)
- **Club Dining Storefront (`/`):**
  - Browse all active club restaurants and cafes with venue photos, opening hours, estimated preparation times, and item counts.
  - Search by venue name, club zone, description, or dish name; filter by **Category** and **Club Zone**.
  - Scan or download printable QR codes for the main portal or any individual venue (`/qr/download`).
- **Menu & Cart Checkout (`/Menu/{id}`):**
  - View categorized menu items with dish photos, descriptions, prices (EGP), and "Popular" tags.
  - Interactive cart with add/increment/decrement/remove controls, live subtotal, club service fee (`15 EGP` default), and grand total (recalculated authoritatively on the server).
  - **Supported Payment Methods:**
    - **Digital Wallet:** Displays the venue's wallet number (with one-click copy) and account holder name. Requires uploading a transfer screenshot (JPG, PNG, or WEBP, max 5 MB).
    - **InstaPay:** Displays the venue's mobile number, InstaPay address (with copy buttons), and account holder name. Requires uploading a transfer screenshot (JPG, PNG, or WEBP, max 5 MB).
    - **Cash on Delivery:** Places the order directly into `Pending` (`Unpaid`) with no screenshot required.
    - *(Legacy `Member Card` and `Credit / Debit Card` options are removed and rejected on the server.)*
- **Order Tracking & Proof Re-upload (`/Order/Track`):**
  - Immediately after checkout, clients receive a secure **Track Order & Payment Status** link protected by a random `ClientAccessToken`, and can also look up orders anytime via **Order Number + Mobile Number**.
  - Displays live fulfillment status (`Awaiting Payment Verification`, `Pending`, `Preparing`, `Delivering`, `Completed`, `Cancelled`), payment status, items, and totals.
  - If a Club Admin deletes an invalid/fake transfer screenshot, the order returns to **Unpaid** and the client can upload a replacement screenshot directly from `/Order/Track`.
- **Clean Promotional Banners:**
  - Displays active Header and Bottom offer banners labeled with the Club Admin-configurable offer badge (default: **`Special Offer`**) with click tracking (`/ad/click/{id}`).
  - Sponsorship sales copy (`FEATURED CLUB SPONSOR`, `OFFICIAL CLUB PARTNER`, and `Advertise With Gezira Club`) is hidden from the client side.

---

### Level 2: Restaurant / Cafe Admin
Accessible via `/Account/Login` → redirects automatically to `/venue`. Every page, query, and mutation is strictly isolated server-side to the authenticated venue's `RestaurantId` claim.

- **Venue Dashboard (`/venue`):**
  - Live KPI strip for the venue's own orders, completed orders, menu availability, and visibility status.
  - Quick access to recent orders with inline status updates.
  - Displays the venue-only **`Advertise With Gezira Club`** promotional banner and Commercial Sponsorship Packages modal (using Club Admin-editable text).
- **Venue Analytics (`/venue/analytics`):**
  - Scoped strictly to the signed-in venue only (any tampered query parameters are ignored).
  - Filter by **Day**, **Week**, **Month**, or **Year** with a reference date picker.
  - Displays **Gross Dining Sales**, **Net Venue Payout**, **Club Commission**, **Confirmed Orders** (plus Unconfirmed & Cancelled counts), period revenue trends, top-selling menu items, and confirmed orders list.
  - Counts **only confirmed payments**.
- **Venue Orders & Proof Review (`/venue/orders`):**
  - Filter by status (`Awaiting Payment Verification`, `Pending`, `Preparing`, `Delivering`, `Completed`, `Cancelled`) or search by order number, member, or zone.
  - **Review Payment Proof:** View privately stored transfer screenshots for own venue's active orders and click **Confirm Payment & Start Preparation** after verifying receipt of funds.
  - **Update Order Status:** Advance fulfillment statuses (server blocks starting preparation on unconfirmed Digital Wallet / InstaPay orders).
  - **Soft Delete Cancelled Orders:** Only orders in saved `Cancelled` status can be soft-deleted, with a **required reason**. Deleted orders move to the read-only **Deleted Orders** audit table showing who, role, when, and why.
  - *(Venues cannot delete payment proof images and cannot view soft-deleted proof images.)*
- **Menu & Dish Photos (`/venue/menu`):**
  - Add new dishes/drinks, edit names/categories/prices/prep times/descriptions, upload or replace dish photos, toggle **Available / Sold Out**, and remove items for their own venue.
- **Venue Profile & Photo (`/venue/profile`):**
  - Upload/replace the venue's storefront photo/logo and update opening hours, preparation time, brand accent color, and description.
- **Payment Settings & Audit Log (`/venue/payment-settings`):**
  - Edit the venue's own **Digital Wallet** (number, account holder name) and **InstaPay** (mobile number, InstaPay address, account holder name).
  - Every field change is automatically recorded in a permanent, read-only **Payment Settings Change Log** visible on the page.

---

### Level 3: Club Admin
Accessible via `/Account/Login` → redirects automatically to `/admin/admin/club`.

- **Executive Overview (`/admin/admin/club`):**
  - Platform-wide KPIs: Total Club Revenue (confirmed dining commissions + active monthly ad revenue), Club Commission Earned, Monthly Sponsorship Revenue, Active Venues, Ad Views/Clicks/CTR, Recent Member Orders, and Top Sponsorship Campaigns.
- **Combined & Per-Venue Analytics (`/admin/admin/club/analytics`):**
  - View analytics **combined across all venues** or filtered to **any individual venue**.
  - Filter by **Day**, **Week**, **Month**, or **Year** with reference date selection.
  - Includes Confirmed Orders, Gross Dining Sales, Club Commission Earned, Net Venue Payouts, Service Fees, period revenue trend bars, Top Selling Items, and a full **Per-Venue Performance Table** with one-click drill-down.
- **Restaurants & Cafes Management (`/admin/admin/club/restaurants`):**
  - Full CRUD for venues, club commission rates (`%`), visibility toggle, featured toggle, printable QR codes, and menu management (`/admin/admin/club/menu/{restaurantId}`).
  - **Venue Account Provisioning:** Adding a venue requires setting its unique **Venue Login Email** and **Password** (hashed immediately). Editing a venue displays its login email and allows updating the email or resetting the password.
- **Member Orders & Accounting (`/admin/admin/club/orders`):**
  - Filter across all venues by status or search query, update order statuses, sync orders to Odoo accounting (`SyncOrderToOdoo`), review payment proofs, and confirm payments.
  - **Cancelled-Only Soft Delete:** Soft-delete `Cancelled` orders with a **required reason**, recorded permanently in the read-only **Deleted Orders** audit trail.
  - **Club Admin-Only Proof Deletion:** Soft-delete fake or invalid transfer screenshots with a **required reason**. The order automatically returns to **Unpaid** (`Awaiting Payment Verification`) so the client can upload a new image.
- **Payment Audit Logs (`/admin/admin/club/payment-audit`):**
  - **Deleted Payment Proof Images (Club Admin Only):** Immutable archive showing the deleted screenshot thumbnail + full-size viewer (`/payment-proofs/{id}`), Order Number, Venue, Deleted By, Timestamp, and Reason.
  - **Venue Payment Settings Change Log:** Immutable cross-venue log of every wallet/InstaPay field change (Venue, Field, Old Value → New Value, Actor, Role, Timestamp).
- **Header & Bottom Banner Ads & Editable Labels (`/admin/admin/club/ads`):**
  - Create, edit, pause/resume, schedule, and delete Header Spotlight and Bottom Showcase banner campaigns with live visual preview, monthly fee tracking, impressions, clicks, and CTR.
  - **Banner & Promotional Labels Editor:** Customize the client banner badge text (default: `Special Offer`), the venue-only advertising heading (default: `Advertise With Gezira Club`), and its subtitle directly from the dashboard.

---

## Order Lifecycle, Payments & Revenue Rules

### Payment & Fulfillment Flow
1. **Digital Wallet & InstaPay Orders:**
   - Placed with a validated, privately stored transfer screenshot → starts in **`Awaiting Payment Verification`** (`PaymentStatus = PendingVerification`).
   - Server blocks transitioning to `Pending`, `Preparing`, `Delivering`, or `Completed` until payment is confirmed (`Cancelled` is allowed).
   - Once the Venue or Club Admin confirms payment → `PaymentStatus = Confirmed`, `PaymentConfirmedAt` & `PaymentConfirmedBy` are recorded, and status advances to **`Preparing`**.
   - If Club Admin soft-deletes a fake/invalid proof → `PaymentStatus = Unpaid`, `PaymentConfirmedAt/By` cleared, status returns to **`Awaiting Payment Verification`**, and the client can upload a replacement screenshot via `/Order/Track`.
2. **Cash on Delivery Orders:**
   - Starts in **`Pending`** (`PaymentStatus = Unpaid`).
   - Automatically transitions to `PaymentStatus = Confirmed` when marked **`Completed`** (and reverts to `Unpaid` if moved back out of `Completed`).

### Revenue Calculation Rules
All revenue metrics across **Executive Overview**, **Member Orders**, **Club & Venue Analytics**, and **Odoo Commission Summary** count **only confirmed, non-cancelled, non-deleted orders** (`!IsDeleted && !IsCancelled && PaymentStatus == "Confirmed"`):

- **Subtotal (Gross Dining Sales / GMV):** `Sum(UnitPriceEGP * Quantity)`
- **Service Fee:** Configured via `AppSettings:DefaultServiceFeeEGP` (default `15.00 EGP`)
- **Club Commission:** `Round(SubtotalEGP * (CommissionRatePercent / 100), 2)`
- **Net Venue Payout:** `SubtotalEGP - ClubCommissionEGP`
- **Order Total Paid by Member:** `SubtotalEGP + ServiceFeeEGP`
- **Total Club Revenue (Overview):** `Confirmed Club Commissions + Active Monthly Banner Ad Fees`

---

## Security & Audit Architecture

- **Password Hashing (`PasswordHashingService`):** PBKDF2-HMAC-SHA256 with 100,000 iterations, 16-byte random salt per password, 32-byte derived key, and `CryptographicOperations.FixedTimeEquals` verification. No plaintext password comparison is used for login.
- **Server-Side Authorization & Tenant Isolation:**
  - Role-based authorization (`[Authorize(Roles = "ClubAdmin")]` / `[Authorize(Roles = "RestaurantAdmin")]`) enforced on all controllers and API endpoints.
  - `VenueController` validates the signed-in user's `RestaurantId` claim against active `VenueAccounts` on every request and ignores client-supplied `RestaurantId` values.
  - Cross-role or cross-venue requests return `403 Forbidden` (with `/Account/AccessDenied` for browser navigation).
- **Image Validation & Private Proof Storage:**
  - Public storefront images (`restaurants`, `menus`, `ads`) are validated by extension, file signature magic bytes, and size (max 10 MB) and stored in external `uploads/`.
  - **Payment proof screenshots** are strictly validated (JPG/PNG/WEBP extension, magic bytes, max 5 MB) and stored in `private-uploads/payment-proofs/` (outside `wwwroot` and **never** mapped in `UseStaticFiles`).
  - Served exclusively through `PaymentProofsController` (`/payment-proofs/{proofId}`) with `Cache-Control: no-store, no-cache, private` and `X-Content-Type-Options: nosniff`. Only `ClubAdmin` can access soft-deleted proof images.
- **Immutable Audit Logs & Soft-Delete Invariants (`AppDbContext.SaveChanges`):**
  - `OrderDeletionLogs`, `VenuePaymentSettingLogs`, and `PaymentProofDeletionLogs` are enforced **append-only** — any attempt to update or delete an audit row throws `InvalidOperationException`.
  - Soft-deleted `ClubOrders` (and their `ClubOrderItems`) and soft-deleted `PaymentProofs` are **permanently read-only** — they cannot be modified, restored, or hard-deleted, and soft-deletion requires actor, timestamp, and reason at the `DbContext` level.
- **CSRF / Antiforgery Protection:** Enabled on all HTML forms and checkout POST endpoints with `GracefulAntiforgeryFilter` for seamless token refresh on form submissions.

---

## Database Schema & Migrations

SQLite tables managed via EF Core migrations (applied automatically in `DbSeeder.Seed`):

| Table | Purpose |
| :--- | :--- |
| `Restaurants` | Venues, branding, commission %, active/featured flags, Digital Wallet & InstaPay receiving details |
| `MenuItems` | Dishes & beverages linked to `Restaurants` (Cascade delete) |
| `VenueAccounts` | 1:1 hashed login accounts linked to `Restaurants` (unique `NormalizedEmail` & `RestaurantId`) |
| `AdminUsers` | Hashed Club Admin accounts (unique `NormalizedEmail`) |
| `ClubOrders` | Orders, totals, commission, fulfillment status, payment confirmation state, `ClientAccessToken`, soft-delete metadata |
| `ClubOrderItems` | Line items snapshotted at order placement time |
| `PaymentProofs` | Privately stored transfer screenshot metadata + soft-delete metadata |
| `BannerAds` | Header & Bottom ad campaigns with schedules, fees, impressions, and clicks |
| `SiteSettings` | Key-value store for Club Admin-editable banner & promotional labels |
| `OrderDeletionLogs` | Immutable audit log for soft-deleted cancelled orders |
| `VenuePaymentSettingLogs` | Immutable audit log for every venue Digital Wallet / InstaPay edit |
| `PaymentProofDeletionLogs` | Immutable audit log for Club Admin-deleted payment proof images |

### Applied Migrations
1. `20261224000000_InitialCreate`
2. `20261225000000_AddOrderSoftDelete`
3. `20261226000000_AddVenueAccountsAndOrderDeleteAudit`
4. `20261226010000_AddOrderPaymentConfirmationAndAnalyticsIndexes`
5. `20261226020000_AddPaymentMethodsAndPrivateProofs`
6. `20261226030000_AddPaymentAuditLogs`
7. `20261226040000_AddSiteSettings`

---

## REST API & Odoo ERP Integration

| Method & Route | Auth | Description |
| :--- | :--- | :--- |
| `POST /api/orders` | Public + Antiforgery | Place a client order (`multipart/form-data` with `proofFile` for Digital Wallet/InstaPay; also accepts JSON for Cash on Delivery) |
| `GET /api/orders/{id}` | ClubAdmin / Venue (own) / `X-Api-Key` | Retrieve order details, payment status, and soft-delete metadata |
| `PATCH` / `PUT /api/orders/{id}/status` | ClubAdmin / Venue (own) / `X-Api-Key` | Update fulfillment status (enforces payment-confirmation prep guard and CoD completion confirmation) |
| `DELETE /api/orders/{id}` | ClubAdmin / Venue (own) / `X-Api-Key` | Soft-delete a saved `Cancelled` order; requires JSON body `{ "reason": "..." }` |
| `GET /api/odoo/commission-summary` | ClubAdmin / `X-Api-Key` | Per-vendor gross sales & commission summary for a date range (`?from=&to=`), counting **confirmed payments only** |
| `GET /payment-proofs/{proofId}` | ClubAdmin / Owner Venue (active only) | Streams private transfer screenshot bytes |
| `GET /qr/download` | Public | Generates downloadable PNG QR code for the portal or a venue menu |
| `GET /ad/click/{id}` | Public | Atomically increments banner click counter and redirects to sponsor URL |

---

## Project Structure

```text
GeziraClubDine/
├── Controllers/
│   ├── AccountController.cs          # Unified hashed login, logout, access denied
│   ├── AdminController.cs            # Club Admin dashboard, venues, menus, orders, analytics, ads, audit logs
│   ├── VenueController.cs            # Isolated Restaurant/Cafe Admin portal (/venue)
│   ├── HomeController.cs             # Client storefront, ad click redirect, QR download
│   ├── MenuController.cs             # Client menu, checkout (multipart proof upload), order tracking & proof re-upload
│   ├── PaymentProofsController.cs    # Authorized private proof image streaming
│   └── Api/
│       ├── OrdersApiController.cs    # Scoped Orders REST API
│       └── OdooWebhookController.cs  # Odoo commission summary API
├── Data/
│   ├── AppDbContext.cs               # EF Core context + immutable audit & soft-delete invariants
│   ├── DbSeeder.cs                   # Auto-migration + demo venues, accounts, payment details, ads, settings
│   └── DemoImageCatalog.cs           # Demo & placeholder image resolution
├── Filters/
│   └── GracefulAntiforgeryFilter.cs  # Friendly antiforgery token refresh for browser form POSTs
├── Migrations/                       # EF Core SQLite migrations & model snapshot
├── Models/                           # Domain entities, audit log entities, and view models
├── Services/
│   ├── AnalyticsService.cs           # Confirmed-payment revenue & day/week/month/year analytics
│   ├── AppStoragePaths.cs            # External runtime data, public uploads, and private proof paths
│   ├── ImageUploadService.cs         # Magic-byte/size validation for public & private images
│   ├── OdooIntegrationService.cs     # Odoo JSON-RPC order payload & sync
│   ├── OrderManagementService.cs     # Order status transitions, payment confirmation, soft deletes
│   ├── PasswordHashingService.cs     # PBKDF2-HMAC-SHA256 hashing & verification
│   ├── QrCodeService.cs              # Branded QR code generator
│   └── SiteSettingsService.cs        # Editable banner & promotional labels
├── Views/
│   ├── Account/                      # Login, AccessDenied
│   ├── Admin/                        # Index, Analytics, Restaurants, Menu, Orders, PaymentAudit, Ads
│   ├── Venue/                        # Index, Analytics, Profile, Menu, Orders, PaymentSettings
│   ├── Home/                         # Index, Error
│   ├── Menu/                         # Details, TrackOrder
│   └── Shared/                       # _Layout, _AdminLayout, _VenueLayout, _AdBannerSlot
├── wwwroot/                          # Static CSS, JS, demo & placeholder images
├── appsettings.json
└── Program.cs
```

---

## Configuration (`appsettings.json`)

Key configuration sections in `appsettings.json`:

- **`ConnectionStrings:DefaultConnection`**: Leave blank to use the external runtime SQLite path (`%LocalAppData%\GeziraClubDine\gezira_club_dine.db`), or specify a custom SQLite connection string.
- **`Storage:DataRoot`** *(optional)*: Override the external root directory for SQLite DB, DataProtection keys, public uploads, and private payment proofs.
- **`AdminAuth:Username` / `AdminAuth:Password`**: Initial Club Admin credentials hashed and seeded into `AdminUsers` on first startup.
- **`AppSettings:DefaultServiceFeeEGP` / `DefaultCommissionPercent`**: Default club delivery/service fee (`15.0 EGP`) and default venue commission rate (`8.0%`).
- **`OdooIntegration`**: Configure `Enabled`, `BaseUrl`, `Database`, `Username`, `ApiKey` (also enables `X-Api-Key` API access once changed from the placeholder), and ERP product/POS IDs.
