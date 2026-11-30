# Import Articles

A simple, clean site for sourcing and import guides, built with:

- **Backend:** ASP.NET Core (.NET 10), MongoDB, JWT auth, role/permission based access
- **Frontend:** Angular 21 (standalone components, signals)
- **Payments:** Stripe, Razorpay and PayPal (one-time payment per product order)

## Features

- Public article library with categories, search and paging
- Admin panel for items (draft, submit for review, publish/unpublish), categories, landed-cost rates, orders, members and roles. A single item type covers both plain articles and buyable products. An item with price tiers is buyable, otherwise it is a plain article.
- Member accounts, with purchase history under `/account/orders`
- Saved delivery addresses under `/account/addresses` (up to 10, one default). Checkout requires a saved address, which is copied onto the order.
- Role management (Admin, Editor, Author, Member) with editable permissions
- Order lifecycle with tracking: moving an order to Shipped can record a carrier and tracking number, which members see under `/account/orders`
- Refunds are request-based. Members raise a request with a reason (`POST api/orders/{id}/refund-request`) from their orders page. Admins with `orders.refund` approve it (`POST api/orders/{id}/refund`) or decline it (`POST api/orders/{id}/refund-request/reject`). Approved refunds go through the original gateway for Razorpay, PayPal and Stripe. GST is not refunded: each order stores its GST portion at checkout (IGST rate from Admin → Landed cost) and the refund is the amount minus that GST. Members never see gateway refund details.
- Invoices as HTML (`GET api/orders/{id}/invoice`), available to the buyer and to admins with order access
- Audit log of admin actions (order status and refunds, payment and email settings, member and role changes) at **Admin → Audit log**, permission `audit.view`
- Analytics cards and warnings on **Admin → Orders** (`GET api/admin/analytics`), including abandoned checkouts and missing gateway or SMTP setup

## Prerequisites

- .NET SDK 10
- Node.js 22.22+ (Angular 21 CLI)
- A MongoDB database (MongoDB Atlas free tier works)

## Configuration

Secrets are never stored in source. Set them with environment variables (`Section__Key` form) or `dotnet user-secrets` from `backend/ImportArticles.Api`.

| Key | Purpose |
| --- | --- |
| `Mongo__ConnectionString` | MongoDB connection string (Atlas URI) |
| `Mongo__Database` | Database name (default `import_articles`) |
| `Jwt__Key` | Signing key, at least 32 characters |
| `Frontend__BaseUrl` | Site URL used for payment return links (default `http://localhost:4200`) |
| `Seed__AdminEmail` / `Seed__AdminPassword` | Admin account created on first start |
| `Encryption__Key` | Base64-encoded 32-byte AES key that encrypts payment secrets in MongoDB. Generate with `[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))`. Losing it makes stored gateway secrets unreadable |
Email (SMTP) is not configured in files or environment variables. Sign in as an admin and open **Admin → Email** to set the SMTP host, port, sender, and credentials (the password is encrypted with `Encryption__Key`), then use **Send test email** to verify. Until SMTP is saved, reset codes are written to the API log as a warning instead of emailed. This works for local testing only. Turn off **Console fallback** in that screen to make sending fail loudly.

Password reset flow: `POST api/auth/password/forgot` emails a 6-digit code valid for 10 minutes, with a 60-second resend cooldown. `POST api/auth/password/reset` accepts the code and a new password. A code allows 5 wrong attempts and is single use. The forgot endpoint always returns the same message, so it does not reveal which emails are registered.


Payment gateway keys are not configured in files or environment variables. Sign in as an admin and open **Admin → Payments** to enable each gateway and save its keys. Stripe starts disabled. A gateway appears at checkout only when it is enabled, has its keys, and supports the plan's currency.


## Running locally

Backend (listens on `http://localhost:5141`):

```powershell
cd backend
$env:Mongo__ConnectionString = "mongodb+srv://<user>:<password>@<cluster>/"
$env:Jwt__Key = "<at-least-32-random-characters>"
$env:Seed__AdminEmail = "admin@example.com"
$env:Seed__AdminPassword = "<strong-password>"
dotnet run --project ImportArticles.Api
```

Frontend (listens on `http://localhost:4200`, proxies `/api` to the backend):

```powershell
cd frontend
npm install
npm start
```

Admin panel: sign in with the seed admin account, then open `/admin`.

## Tests

```powershell
dotnet test backend/ImportArticles.slnx
cd frontend; npx ng build
```

## Payments notes

- Payments are one-time only. Each order is charged once and no subscriptions are created.
- The tier price is the landed price per piece (duty paid, by sea). The breakdown is worked backwards from tier × quantity, and the charge is the breakdown's sea "Total payable" from the server, so the buy box and the amount deducted always match.
- If the tier is too low to cover freight and the fixed order cost (₹900 by default), the charge is the full landed total instead of the tier price.
- Freight is set globally in **Admin → Landed-cost rates** (sea ₹ per CBM, air ₹ per kg). Each product can override either rate in the admin item form. A blank product rate uses the global rate.
- Stripe only accepts USD, so it is hidden at checkout for INR items.
- Refunds exclude GST. A member can request a refund for a paid order that has a gateway payment ID, and an admin must approve it. Orders placed before this change have no stored GST split, so they refund the full amount.
- The invoice shows the GST included in the total and the refunded amount.
- Shipping email notifications and gateway webhooks are not implemented yet.

## Catalog notes

- Item images are stored under `backend/ImportArticles.Api/uploads` and served at `/uploads`. JPEG, PNG and WebP up to 5 MB each.
- Landed-cost rates are placeholders until confirmed. Set them in **Admin → Landed-cost rates**.
- Footer company details (legal name, GST, IEC, certificate, copyright holder) are placeholders in the `Company` section of `appsettings.json`.
- `/sitemap` is the HTML sitemap and `/sitemap.xml` is the XML sitemap.
- Gateway secrets are encrypted with AES-256-GCM before they are saved to the `payment_settings` MongoDB collection, using `Encryption:Key`. The API never returns a full secret, only a masked hint. Back up `Encryption:Key` with the database, because the data cannot be decrypted without it.
- Checkout creates an order, then redirects (Stripe, PayPal) or opens Razorpay Checkout.
- Orders are marked paid when the return page confirms the payment with the gateway. Webhooks are not implemented yet, so a customer who closes the browser before returning may need manual reconciliation.
- Use sandbox/test keys until you are ready to go live.
