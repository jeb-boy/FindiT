# Deployment Readiness Checklist

## Completed in this upgrade

- [x] Modern minimal UI (emerald/teal accent, light surfaces, responsive)
- [x] Student auth: register, login, JWT, protected routes
- [x] Item CRUD with ownership, pagination, search, filters
- [x] Image upload validation (type, size) + local storage path
- [x] Claim system with duplicate/own-item prevention
- [x] Admin claim approve/reject + notifications
- [x] QR code generation on approval + one-time verify endpoint
- [x] In-app notifications (create, list, mark read)
- [x] Campus locations seeded + API; coordinates on items
- [x] Admin analytics, activity log, CSV export, user list
- [x] Rate limiting on auth, CORS config, health endpoint
- [x] Role-based authorization on admin routes
- [x] Environment-based configuration templates
- [x] Comprehensive README

## Before production go-live

- [ ] Change default admin password and JWT key
- [ ] Generate and apply EF Core migrations (`dotnet ef migrations add` / `database update`)
- [ ] Point `Cors:AllowedOrigins` at the real frontend URL
- [ ] Configure managed PostgreSQL and connection string via secrets
- [ ] Switch image storage to S3/Azure/Cloudinary if multi-instance
- [ ] Build frontend with production `VITE_API_BASE_URL`
- [ ] Enable HTTPS only; disable Swagger in production (already gated)
- [ ] Add automated tests (auth, claims, ownership)
- [ ] Set up backups for PostgreSQL
- [ ] Review rate limits and add WAF if public internet facing

## Known limitations

- Interactive Leaflet map UI is data-ready; full map component can be added using the existing `react-leaflet` dependency.
- PDF report generation not implemented (CSV is available).
- Cloud image provider is a stub — extend `ImageService`.
- No email/SMS delivery for notifications (in-app only).
