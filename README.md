# Dawiny Backend (.NET 8 Clean Architecture & Microservices)

Pharmacy & Medicine Delivery platform backend structured with **Clean Architecture** and **Database-per-Service Microservices**.

## Solution Structure

```text
Dawiny/
├── docs/
│   └── dawiny-schema.drawio         # Editable ERD for all microservices
└── src/
    ├── BuildingBlocks/
    │   └── Dawiny.BuildingBlocks    # Shared Result<T>, Error, BaseEntity, PagedList
    └── Services/
        └── Identity/                # Service 1 (Implemented)
            ├── Identity.Domain
            ├── Identity.Application
            ├── Identity.Infrastructure
            └── Identity.API
```

## Implemented Service: `Identity.API`

### Auth (`/api/v1/auth`)
- `POST /register`
- `POST /login` (Email or Phone)
- `POST /refresh-token`
- `POST /logout`
- `POST /forgot-password`
- `POST /resend-otp`
- `POST /verify-otp`
- `POST /reset-password`
- `POST /google`

### Profile (`/api/v1/profile`)
- `GET /`
- `PUT /`
- `PUT /change-password`
- `POST /avatar`
- `DELETE /`

### Addresses (`/api/v1/addresses`)
- `GET /`
- `GET /default`
- `GET /{id}`
- `POST /`
- `PUT /{id}`
- `DELETE /{id}`
- `PATCH /{id}/default`

## Next Services (Planned)
1. `Catalog.Service` (Categories, Products, Pharmacies, Pharmacy Stock)
2. `Ordering.Service` (Cart, Orders, Delivery Drivers, Live Tracking)
3. `Prescription.Service` (Upload, OCR extraction, Product matching)
4. `Payment.Service` (Saved Cards/Wallets, Payment Initiation, Webhooks)
5. `Notification.Service` (Device Tokens, Push Notifications)
6. `ApiGateway` (YARP)
