# Gezira Sporting Club — Dining & Ad Revenue SaaS (ASP.NET Core 10.0 MVC)

## Quick Start
```bash
dotnet restore
dotnet run
```
- **Storefront**: `http://localhost:5000` (or `https://localhost:7150` with the `https` profile)
- **Admin Dashboard**: `http://localhost:5000/admin/admin/club` (`admin@geziraclub.com` / `GscAdmin@2026`)
- **Swagger / Odoo API**: `http://localhost:5000/swagger`

## Key Features
1. **Club Restaurant & Cafe Ordering**: Category/Zone filtering, live menu browsing, cart, member ID & table/zone checkout, automatic commission calculation.
2. **Full Admin CRUD**: Add/Edit/Delete Restaurants, Menu Items, and Header/Bottom Banner Ads with impression/click/CTR tracking.
3. **Branded QR Code Engine (`QRCoder`)**: Generates scannable GSC-blue QR codes for the club portal and each restaurant menu with one-click PNG download.
4. **Odoo ERP Integration (`OdooIntegrationService` & `OdooWebhookController`)**: JSON-RPC order sync and commission summary API ready for Odoo POS, Accounting, and Subscriptions.
