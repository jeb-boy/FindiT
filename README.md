# FindIt – Campus Lost & Found

Modern campus lost-and-found platform: React 18 + TypeScript (Vite) frontend and ASP.NET Core 9 Web API with EF Core + PostgreSQL.

## Features

### Student
- Registration & JWT login (BCrypt passwords)
- Report lost / found items with photo upload
- Browse, search, filter, paginate items
- Claim found items with ownership proof
- Personal dashboard stats
- In-app notifications
- Campus location selection (map-ready coordinates)
- Responsive light UI (emerald accent)

### Administrator
- Claim review & approve / reject
- QR-code handover generation & one-time verification
- Item overview & CSV export
- User list
- Analytics (category breakdown, monthly volume, approval rate)
- Activity log

### Platform
- Role-based authorization
- Ownership checks on student resources
- Rate-limited auth endpoints
- Health check `/api/v1/health`
- Configurable CORS & image storage
- Seeded categories, admin account, campus locations

## Prerequisites

- Node.js 20+
- .NET 9 SDK
- PostgreSQL 15+

## Local setup

### 1. Database

```bash
createdb findit   # or use your preferred method
```

### 2. Backend

```bash
cd backend
cp appsettings.Development.example.json appsettings.Development.json
# Edit connection string, Jwt:Key (≥32 chars), Admin password
dotnet restore
dotnet tool install --global dotnet-ef   # once
dotnet ef migrations add InitialCreate
dotnet ef database update
dotnet run
```

API listens on the URL printed in the console (typically `http://localhost:5xxx`). Swagger is available in Development.

### 3. Frontend

```bash
cd frontend
npm install
# optional: echo "VITE_API_BASE_URL=http://localhost:5xxx/api/v1" > .env
npm run dev
```

Open http://localhost:5173.

**Default admin (change immediately):**  
`admin@findit.local` / `ChangeThisAdminPassword!`

## Environment variables

| Variable | Where | Description |
|----------|--------|-------------|
| `ConnectionStrings__DefaultConnection` | Backend | PostgreSQL connection string |
| `Jwt__Key` | Backend | ≥32 character secret |
| `Jwt__Issuer` / `Jwt__Audience` | Backend | Token issuer / audience |
| `Cors__AllowedOrigins__0` | Backend | Allowed frontend origin(s) |
| `Admin__Email` / `Admin__Password` | Backend | Seed admin (first run only) |
| `ImageStorage__Provider` | Backend | `Local` (default) or cloud |
| `ImageStorage__BaseUrl` | Backend | Public base URL for images |
| `VITE_API_BASE_URL` | Frontend | API root, e.g. `https://api.example.com/api/v1` |

Never commit real secrets. Use platform secret stores in production.

## Production deployment notes

### Backend (e.g. Render, Railway, Azure)

1. Set environment variables listed above.
2. Use a managed PostgreSQL instance.
3. Run migrations on deploy: `dotnet ef database update` (or apply SQL from migrations).
4. Set `ASPNETCORE_ENVIRONMENT=Production`.
5. Restrict CORS to your frontend origin(s).
6. Serve uploaded images via object storage when possible; local `wwwroot/uploads` is fine only for small single-instance deploys.

### Frontend (e.g. Vercel, Netlify, Cloudflare Pages)

```bash
cd frontend
npm ci
npm run build
```

Deploy the `dist/` folder. Set `VITE_API_BASE_URL` to the public API URL **at build time**.

Configure SPA fallback so all routes serve `index.html`.

### Health check

`GET /api/v1/health` — use for load-balancer probes.

## QR handover flow

1. Admin approves a claim → system generates a one-time QR code on the item.
2. Claimant (or admin) can retrieve the QR image from `GET /api/v1/qr/{itemId}` (authorized).
3. At physical handover, admin submits the code to `POST /api/v1/qr/verify`.
4. Item is marked **Returned**; QR cannot be reused.

## API overview

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| POST | `/auth/register` | — | Student registration |
| POST | `/auth/login` | — | Login |
| GET | `/items` | — | List (search, filter, paginate) |
| POST | `/items` | Student/Admin | Create report |
| POST | `/items/upload` | Auth | Image upload |
| POST | `/items/{id}/claims` | Auth | Submit claim |
| GET | `/claims/mine` | Auth | My claims |
| GET | `/notifications` | Auth | Notifications |
| GET | `/locations` | — | Campus locations |
| GET | `/admin/claims` | Admin | All claims |
| PATCH | `/admin/claims/{id}/status` | Admin | Approve/reject |
| GET | `/admin/analytics` | Admin | Stats |
| GET | `/admin/export/csv` | Admin | CSV export |
| POST | `/qr/verify` | Admin | Confirm handover |

## Development commands

```bash
# Frontend
cd frontend && npm run build        # production build + typecheck

# Backend
cd backend && dotnet build
cd backend && dotnet test           # when tests are added
```

## Limitations / next steps

- Cloud image storage (S3 / Azure Blob / Cloudinary) is stubbed; wire your provider in `ImageService`.
- Full interactive Leaflet map UI is prepared via coordinates; tile rendering needs client-side Leaflet (package already listed).
- PDF export of reports is not yet implemented (CSV is available).
- Unit/integration test suite should be expanded for CI.
- Dark mode CSS variables can be extended from the current light theme.

## License

Educational / campus use. Change default credentials before any shared deployment.
