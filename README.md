*This project has been created as part of the 42 curriculum by aalmadad, snazzal, mshershe, amrashid, nagha.*
# MrKrabs — Collaborative Financial Tracker

## Description

MrKrabs is a full-stack financial management platform developed for the ft_transcendence project at 42 Amman. It enables individuals and groups to manage their income, expenses, budgets and savings through personal and shared workspaces with manual loggng (no bank accounts linked to our platform)

The application combines secure authentication, role-based permissions, real-time collaboration, financial analytics, data exporting and privacy management. An administration portal provides tools for managing users, organizations and platform activity.

## Instructions

### Prerequisites

- Git, Docker Engine or Docker Desktop, Docker Compose v2 and GNU Make.
- OpenSSL for local TLS certificates and JWT key generation.
- A modern browser and an available host port 8000.
- Internet access for downloading dependencies, Google OAuth and SMTP services.
- A Google Cloud OAuth web application client and Brevo SMTP credentials with a verified sender for the corresponding authentication features.

The Docker build uses .NET SDK/runtime 10.0, Node.js 24.21.0, Nginx Alpine and SQL Server 2022. Local installations of .NET, Node.js and SQL Server are not required.

### 1. Clone the repository

```bash
git clone https://github.com/Meera-Shersheer/Mr.Krabs.git
cd Mr.Krabs
```

Repository access is required if the repository is private.

### 2. Configure environment variables

```bash
cp srcs/.env.example srcs/.env
```

Fill in the following settings in `srcs/.env`. If the example file is not present, create it using this template.

```dotenv
# JWT
Jwt__Key=YOUR_JWT_SECRET_KEY
Jwt__Issuer=FinancialTracker
Jwt__Audience=FinancialTracker

# Email
Email__Username=YOUR_SMTP_USERNAME
Email__SmtpPort=2525
Email__SmtpHost=smtp-relay.brevo.com
Email__PublicOrigin=https://localhost:8000
Email__Password=YOUR_SMTP_PASSWORD
Email__FromName=MrKrabs
Email__FromAddress=your-verified-email@example.com

# Database
ConnectionStrings__DefaultConnection="Server=database_server,1433;Database=MrKrabs;User Id=sa;Password=YOUR_DATABASE_PASSWORD;Encrypt=True;TrustServerCertificate=True"
ACCEPT_EULA=Y
MSSQL_SA_PASSWORD=YOUR_DATABASE_PASSWORD

# Google OAuth
Authentication__Google__PublicOrigin=https://localhost:8000
Authentication__Google__CompletionPath=/auth/google/callback
Authentication__Google__CompletionOrigin=https://localhost:8000
Authentication__Google__ClientSecret=YOUR_GOOGLE_CLIENT_SECRET
Authentication__Google__ClientId=YOUR_GOOGLE_CLIENT_ID

# Bootstrap administrator
BootstrapAdmin__Email=your-admin-email@example.com
BootstrapAdmin__Password=YOUR_STRONG_ADMIN_PASSWORD
BootstrapAdmin__FullName="Platform Administrator"
```

Generate a random JWT signing key using `openssl rand -base64 32`. The key must contain at least 32 UTF-8 bytes. Use a strong SQL Server password and ensure the password in the connection string matches `MSSQL_SA_PASSWORD`. Setting `ACCEPT_EULA=Y` indicates acceptance of Microsoft's license terms. Configure both bootstrap administrator email and password together.

In Google Cloud Console, configure a Web application OAuth client with the exact authorized redirect URI:

```text
https://localhost:8000/api/auth/google/callback
```

Configure the consent screen and test users where applicable. Set up Brevo SMTP credentials and a verified sender address. Email confirmation and password recovery require working email delivery.

Never commit real credentials, `.env` or private TLS keys.

### 3. Generate HTTPS certificates

From the repository root:

```bash
mkdir -p secrets
openssl req -x509 -newkey rsa:2048 -sha256 -nodes -days 365 \
  -keyout secrets/key.pem -out secrets/cert.pem \
  -subj '/CN=localhost' -addext 'subjectAltName=DNS:localhost,IP:127.0.0.1'
chmod 600 secrets/key.pem
```

Docker Compose mounts the certificate and key as secrets. The self-signed certificate is intended for local evaluation; trust it locally if necessary. Public deployments require a trusted certificate.

### 4. Build and run

```bash
make
docker compose -f srcs/docker-compose.yml ps
```

Open **https://localhost:8000**. SQL Server starts first, the backend applies EF Core migrations and becomes healthy, and Nginx serves the frontend.

### 5. Using MrKrabs

1. Register and confirm your email, or sign in with Google.
2. Complete authenticator-app enrollment and securely retain recovery codes.
3. Open your personal workspace, create categories and record transactions.
4. Create an organization workspace and invite another registered user.
5. Accept the invitation from the second account to collaborate.
6. Create budgets and savings goals, record contributions and explore dashboard reports.
7. Open the organization in two authenticated sessions to demonstrate real-time updates.
8. Use the configured administrator account to access administrative features.

### Maintenance

| Command | Purpose |
|---|---|
| `make` / `make up` | Build and start containers |
| `make down` / `make clean` | Stop and remove containers, preserving named volumes |
| `make fclean` | Remove containers, volumes and images |
| `make re` | Full cleanup and rebuild |
| `docker compose -f srcs/docker-compose.yml logs -f` | Inspect logs |

**Warning:** `make fclean` and `make re` delete persistent database and Data Protection volumes.

## Team Information

| Member | Role | Responsibilities |
|---|---|---|
| Abeer | Technical Lead, Developer | Core backend, database design, concurrency, SignalR, notifications and Docker integration |
| Sondos | Product Owner, Developer | Authentication, account security, administration backend and administrative tests |
| Meera | Project Manager, Developer | Authentication frontend, administration portal, integration and coordination |
| Amal | Developer | Financial frontend, workspace interfaces, dashboard, search, notifications and privacy UI |
| Nora | Developer | Dashboard backend, financial search, reporting, data export and GDPR backend |

## Project Management

Development was divided into feature areas, with frontend and backend components developed on Git branches and integrated into the final submission branch. The technical lead focused on technical decisions, the product owner on functional requirements, and the project manager on coordination. Developers implemented and integrated their assigned components.

GitHub was used for version control, Notion for project organization, Slack and WhatsApp for communication, and Google Meet for discussions and coordination. Integration involved agreeing on API contracts, DTOs, authorization rules, error handling and real-time event names.

## Technical Stack

| Layer | Technology | Rationale |
|---|---|---|
| Frontend | React 19.2.8, TypeScript, Vite 8.3.0 | Reusable components, typed contracts and efficient builds |
| Styling | Tailwind CSS 4.3.5 | Responsive and consistent interfaces |
| Routing and forms | React Router, React Hook Form, Zod | SPA navigation and input validation |
| Backend | ASP.NET Core Web API, .NET 10 | Structured controllers, dependency injection and middleware |
| ORM | Entity Framework Core 10 | Relational mapping, LINQ, migrations and concurrency handling |
| Database | SQL Server 2022 | ACID transactions, foreign keys, exact decimal values and native rowversion |
| Authentication | ASP.NET Core Identity, JWT, Google OAuth, TOTP | Secure account management and second-factor verification |
| Real time | ASP.NET Core SignalR, SignalR JavaScript client | Authenticated connections and targeted broadcasts |
| Analytics | Recharts, QuestPDF, CSV reporting | Interactive visualization and downloadable reports |
| Email | Brevo SMTP | Account confirmation, recovery and privacy communications |
| Infrastructure | Docker Compose, Nginx, TLS | Reproducible deployment and encrypted external connections |

### Architecture

```mermaid
flowchart LR
    B[Browser] -->|HTTPS / WSS :8000| N[Nginx :443]
    N -->|Static assets| R[React SPA]
    N -->|HTTP API / SignalR| A[ASP.NET Core :8080]
    A -->|EF Core :1433| D[(SQL Server)]
    A --> E[SMTP service]
    A --> G[Google OAuth]
```

Only Nginx publishes a host port. The backend and database communicate over the internal Docker network. Nginx terminates TLS, proxies API and SignalR requests and provides SPA routing. Named volumes persist SQL Server data and ASP.NET Core Data Protection keys. Database and backend health checks control startup dependencies.

## Database Schema

The schema is defined by `AppDbContext` and EF Core migrations, including `20261214120515_Final.cs`. ASP.NET Core Identity supplies authentication tables alongside the financial domain.

### Tables and key fields

PK = primary key; FK = foreign key; RV = SQL Server rowversion. Nullable fields are marked with `?`. String lengths are omitted for readability.

| Table | Key fields |
|---|---|
| AspNetUsers | Id (nvarchar, PK), FullName, Email, UserName, PasswordHash, EmailConfirmed (bit), TwoFactorEnabled (bit), CreatedAt (datetime2), LastActiveAt? (datetime2), RefreshToken? (hashed credential), RefreshTokenExpiryTime (datetime2) |
| AspNetRoles | Id (nvarchar, PK), Name, NormalizedName, ConcurrencyStamp |
| AspNetUserRoles | UserId, RoleId (composite PK/FKs) |
| AspNetUserClaims / AspNetRoleClaims | Id (int, PK), UserId or RoleId (FK), ClaimType, ClaimValue |
| AspNetUserLogins | LoginProvider, ProviderKey (composite PK), UserId (FK), ProviderDisplayName |
| AspNetUserTokens | UserId, LoginProvider, Name (composite PK), Value |
| Workspaces | Id (int, PK), Name, Type (int enum), CreatedAt (datetime2), RV |
| WorkspaceMembers | Id (int, PK), WorkspaceId (int FK), UserId (nvarchar FK), Role (int enum), JoinedAt (datetime2), RV |
| WorkspaceInvitations | Id (int, PK), WorkspaceId (FK), InviterUserId (FK), InviteeEmail, Status (int enum), CreatedAt (datetime2), RV |
| Categories | Id (int, PK), Name, WorkspaceId (FK), CreatedByUserId? (FK), RV |
| Transactions | Id (int, PK), Name, Amount (decimal(18,2)), Date (date), Type (int enum), WorkspaceId (FK), CategoryId (FK), CreatedByUserId? (FK), RV |
| SavingGoals | Id (int, PK), Name, TargetAmount and SavedAmount (decimal(18,2)), WorkspaceId (FK), CreatedByUserId? (FK), RV |
| SavingGoalContributions | Id (int, PK), SavingGoalId (FK), CreatedByUserId? (FK), Amount (decimal(18,2)), Date (date) |
| Budgets | Id (int, PK), CategoryId (FK), MonthlyLimit (decimal(18,2)), Date (date), WorkspaceId (FK), CreatedByUserId? (FK), RV |
| Notifications | Id (int, PK), RecipientUserId (FK), ActorUserId? (FK), Msg, CreatedAt (datetime2), IsRead (bit), RV |
| ExportRequests | Id (uniqueidentifier, PK), UserId (FK), Purpose, Format, WorkspaceId?, CategoryId?, StartDate?, EndDate? (date), Status, SubmittedAt, DecidedAt?, ExpiresAt?, DownloadedAt? (datetime2) |
| OwnershipSettings | Id (int, PK), Enabled? (bit), InactivityDays (int), RV |

### Relationships

- Users and workspaces (many-to-many): WorkspaceMembers connects AspNetUsers and Workspaces through UserId and WorkspaceId. Each membership records the user's role (Owner or Member) and joining date.
- Workspaces and invitations (one-to-many): Each workspace can have multiple invitations. Each invitation belongs to one workspace and references the user who sent it. The intended recipient is identified by InviteeEmail.
- Workspaces and financial records (one-to-many): Each workspace can contain multiple categories, transactions, budgets and saving goals. Each of these records belongs to exactly one workspace through WorkspaceId.
- Categories and transactions (one-to-many): A category can classify multiple transactions. Each transaction references one category through CategoryId.
- Categories and budgets (one-to-many): A category can have multiple budgets for different months. Each budget references one category and one workspace.
- Saving goals and contributions (one-to-many): A saving goal can receive multiple contributions. Each contribution belongs to one saving goal through SavingGoalId.
- Users and financial records (one-to-many): A user can create multiple categories, transactions, budgets, saving goals and contributions. These records have a nullable CreatedByUserId foreign key, allowing shared financial records to be retained after account deletion.
- Users and notifications (one-to-many): Each notification has one required recipient (RecipientUserId) and an optional actor (ActorUserId). A user can receive or trigger multiple notifications.
- Users and export requests (one-to-many): Each export or deletion request belongs to one user through UserId. Optional workspace and category identifiers specify report scope.
- Users and platform roles (many-to-many): AspNetUserRoles connects users and roles. Identity also maintains user claims, role claims, external logins and user tokens through their respective relationships.
- Ownership settings: OwnershipSettings is a standalone platform-wide configuration table seeded with an inactivity threshold of 90 days. It controls automatic workspace ownership management and is not tied to a specific workspace.


### Data integrity and concurrency

Unique indexes prevent duplicate workspace memberships, pending invitations, category names and savings goal names within a workspace, and duplicate monthly budgets for the same workspace/category. A filtered unique index prevents duplicate pending export requests for the same user, purpose and format.

Workspace-owned records cascade on workspace deletion where configured. Category references use NoAction to protect linked transactions and budgets. Nullable creator references support retention of shared financial records after account deletion. SQL Server rowversion enables optimistic concurrency, rejecting stale writes instead of silently overwriting newer data. Selected multi-step operations use serializable transactions. Concurrency exceptions and SQL Server deadlocks are mapped to HTTP 409 when the response has not started.

## Features List

| Feature | Functionality | Contributors |
|---|---|---|
| Registration and login | Email/password, email confirmation, password recovery | Sondos, Meera |
| Google OAuth | Google sign-in | Sondos, Meera |
| 2FA and sessions | TOTP enrollment, recovery codes, JWT and refresh flow | Sondos, Meera |
| Personal workspaces | Private financial environment | Abeer, Amal |
| Organizations | Create, edit, delete and manage shared workspaces | Abeer, Amal |
| Membership and invitations | Invite, accept/decline, remove/leave, transfer ownership | Abeer, Amal |
| Categories and transactions | Categorized income and expenses | Abeer, Amal |
| Budgets | Monthly category limits and spending tracking | Abeer, Amal |
| Savings goals | Targets, progress and contributions | Abeer, Amal |
| Notifications | Persistent activity messages, read/delete controls and live refresh | Abeer, Amal |
| Real-time collaboration | Workspace broadcasts and user-specific notifications | Abeer, Amal; Sondos, Meera for admin integration |
| Advanced search | Filtering, sorting and pagination | Nora, Amal |
| Financial dashboard | Summaries, charts, date filters and live updates | Nora, Amal |
| Financial reporting | CSV/PDF generation and download workflows | Nora, Amal |
| Privacy workflows | Data requests, exports, account deletion and confirmation | Nora, Amal; Sondos, Meera for admin integration |
| Admin users | User management, roles and account status | Sondos, Meera |
| Admin workspaces | Workspace oversight, ownership and inactivity settings | Sondos, Meera |
| Admin analytics | Platform dashboard and administrative reports | Sondos, Meera |
| Announcements | Administrator broadcasts | Sondos, Meera |
| Deployment and data integrity | Docker, TLS, migrations, validation and concurrency | Abeer, with team integration |

### Security and privacy

ASP.NET Core Identity handles password hashing and account verification. Access JWTs are held in frontend memory; refresh credentials are delivered through a Secure, HttpOnly, SameSite=Strict cookie and stored as a hash on the server. Refresh and logout require a CSRF-protection header. Workspace membership and role checks restrict financial operations, while administrative endpoints use separate authorization policies.

Frontend and backend validation address input formats and business rules. EF Core parameterizes ordinary LINQ queries, and React escapes ordinary text rendering. These measures reduce common security risks but are not a substitute for security testing.

## Modules

The team selected the following 14 modules from the ft_transcendence v21.2 subject. Major modules are worth 2 points and minor modules are worth 1 point. Points are subject to successful evaluation.

| Module | Type | Points | Implementation and justification | Contributors |
|---|---|---:|---|---|
| Web — Use a framework for both the frontend and backend | Major | 2 | React and ASP.NET Core provide structured frontend and backend architecture. | All developers |
| Web — Use an ORM for the database | Minor | 1 | Entity Framework Core provides relational mapping, LINQ queries, migrations and concurrency support. | Backend developers |
| Web — A complete notification system for all creation, update and deletion actions | Minor | 1 | Persistent notifications inform users of financial and workspace changes, with live updates and read/delete controls. | Abeer,Amal |
| Web — Advanced search with filters, sorting and pagination | Minor | 1 | Backend search and pagination combined with frontend filter and sorting controls make financial records easier to navigate. | Amal, Nora |
| Accessibility and Internationalization — Support for additional browsers | Minor | 1 | Cross-browser testing targets consistent functionality and UI/UX in Chrome, Firefox, Edge and Brave. Browser-specific limitations should be documented if observed. | Team |
| Web — Custom-made design system | Minor | 1 | A shared CSS/Tailwind styling system, reusable UI components, consistent color palette, typography and icons support a cohesive interface. The module requires at least 10 reusable components. | CSS/frontend team |
| User Management — Remote authentication with OAuth 2.0 | Minor | 1 | Google OAuth provides an alternative secure sign-in method integrated with the account flow. | Sondos, Meera |
| User Management — Complete 2FA system | Minor | 1 | TOTP authenticator enrollment, verification and recovery codes provide an additional authentication factor. | Sondos, Meera |
| User Management — User activity analytics and insights dashboard | Minor | 1 | Dashboard summaries and visual insights help users understand their recorded activity and financial patterns. | Nora, Amal |
| Data and Analytics — GDPR compliance features | Minor | 1 | Personal data requests, readable exports, account deletion with confirmation and confirmation emails support user privacy. | Nora, Amal |
| User Management — Organization system | Major | 2 | Organization workspace creation, editing and deletion, invitations, membership removal, ownership and workspace-scoped financial CRUD operations enable collaboration. | Abeer, Amal |
| Web — Real-time features using WebSockets or similar technology | Major | 2 | SignalR, authenticated workspace groups, targeted broadcasts and connection tracking synchronize clients and manage connection/disconnection events. | Abeer, Amal |
| User Management — Advanced permissions system | Major | 2 | Administrative user CRUD, role management, authorization policies and role-specific views and actions restrict privileged operations. | Sondos, Meera |
| Data and Analytics — Advanced analytics dashboard with data visualization | Major | 2 | Interactive charts, real-time refresh, PDF/CSV reports and customizable date ranges and filters help users analyze financial data. | Nora, Amal |
| **Total potential points** | | **19** | **5 major modules (10 points) + 9 minor modules (9 points).** | |

The subject requires 14 validated points. The selected modules provide 19 potential points, five above the minimum. Separate frontend/backend minor framework modules, real-time collaborative features, data export/import and custom modules of choice are not claimed separately.

## Module point summary

| Type | Number of modules | Points per module | Total |
|---|---:|---:|---:|
| Major | 5 | 2 | 10 |
| Minor | 9 | 1 | 9 |
| **Total** | **14** | | **19** |

## Individual Contributions

### Abeer — Technical Lead and Developer

Designed and implemented the core financial backend and relational schema, including workspaces, members, invitations, categories, transactions, budgets, savings goals, contributions and notifications. Implemented workspace authorization, EF Core migrations, rowversion checks, SignalR broadcasting and connection tracking. Integrated Docker Compose, TLS routing, database persistence and backend health checks.

Technical challenges included concurrent modifications, SQL Server cascade-path conflicts and preventing removed members from retaining workspace subscriptions. Solutions include concurrency tokens, explicit deletion behavior, transactional operations and connection/group cleanup.

### Sondos — Product Owner and Developer

Implemented authentication and account security, including email confirmation, password recovery, Google OAuth, 2FA and refresh-token handling. Developed administration endpoints for users, workspaces, roles, analytics, broadcasts and ownership management, with administrative authorization and Postman tests.

Technical challenges included coordinating account state across authentication stages, restricting privileged actions and managing inactive workspace owners. Solutions include Identity-based account handling, token lifecycle controls, authorization policies and ownership-management services.

### Meera — Project Manager and Developer

Implemented authentication frontend flows, including registration/login integration, Google sign-in, email confirmation, password recovery, 2FA enrollment and session refresh. Developed the administration portal for users, workspaces, dashboards, announcements and compliance, and integrated administrative real-time updates and bootstrap setup.

Technical challenges included coordinating redirects and multi-stage authentication, refreshing sessions without persistent access-token storage and synchronizing administrative UI state with backend changes.

### Amal — Developer

Implemented the financial frontend, including workspace management, invitations, categories, transactions, budgets, savings goals, contributions and notifications. Integrated real-time updates, rowversion values, advanced search and pagination, dashboard charts and reports, privacy interfaces and responsive styling.

Technical challenges included synchronizing shared workspace UI state, handling stale writes and permission errors, and keeping date filters and financial values consistent with backend contracts.

### Nora — Developer

Implemented backend dashboard analytics and CSV reporting, advanced financial search, financial data export and GDPR account deletion workflows. Worked on report data preparation, export request handling and preservation of shared financial attribution after account deletion.

Technical challenges included date/category filtering, safe CSV escaping, access-controlled exports and reconciling personal data deletion with shared workspace records.


## Resources

- [ASP.NET Core](https://learn.microsoft.com/aspnet/core/)
- [ASP.NET Core Identity](https://learn.microsoft.com/aspnet/core/security/authentication/identity)
- [Entity Framework Core](https://learn.microsoft.com/ef/core/)
- [EF Core concurrency](https://learn.microsoft.com/ef/core/saving/concurrency)
- [ASP.NET Core SignalR](https://learn.microsoft.com/aspnet/core/signalr/introduction)
- [SQL Server](https://learn.microsoft.com/sql/)
- [React](https://react.dev/learn)
- [TypeScript](https://www.typescriptlang.org/docs/)
- [Vite](https://vite.dev/guide/)
- [Tailwind CSS](https://tailwindcss.com/docs)
- [Recharts](https://recharts.org/)
- [QuestPDF](https://www.questpdf.com/)
- [Docker Compose](https://docs.docker.com/compose/)
- [Nginx](https://nginx.org/en/docs/)
- [Google OAuth 2.0](https://developers.google.com/identity/protocols/oauth2/web-server)
- [Brevo](https://developers.brevo.com/)
- [OWASP Cheat Sheet Series](https://cheatsheetseries.owasp.org/)

### AI usage

The team used AI
during development. ChatGPT assisted with understanding backend architecture, EF Core relationships and concurrency, SignalR, Docker/HTTPS configuration, authentication security, testing approaches and documentation. AI tools also supported coding and troubleshooting. Developers are responsible for reviewing generated suggestions, testing changes and understanding their implementation.

## Repository Structure

```text
Mr.Krabs/
├── .gitignore
├── Makefile
├── README.md
└──  srcs/
    ├── docker-compose.yml
    ├── .env.example
    └── requirements/
        ├── backend/
        │   ├── .dockerignore
        │   ├── Controllers/
        │   ├── Data/
        │   ├── Dockerfile
        │   ├── Dtos/
        │   ├── Hubs/
        │   ├── Migrations/
        │   │   ├── 20261214120515_Final.Designer.cs
        │   │   ├── 20261214120515_Final.cs
        │   │   └── AppDbContextModelSnapshot.cs
        │   ├── Models/
        │   ├── Privacy/
        │   ├── Program.cs
        │   ├── Properties/
        │   │   └── launchSettings.json
        │   ├── Services/
        │   ├── appsettings.Development.json
        │   ├── appsettings.json
        │   ├── backend.csproj
        │   └── backend.http
        └── frontend/
            ├── .dockerignore
            ├── .gitignore
            ├── .oxlintrc.json
            ├── Dockerfile
            ├── index.html
            ├── nginx.conf
            ├── package-lock.json
            ├── package.json
            ├── public/
            │   └── favicon.svg
            ├── src/
            │   ├── App.tsx
            │   ├── api/
            │   ├── assets/
            │   ├── components/
            │   │   ├── layout/
            │   │   └── ui/
            │   ├── features/
            │   │   ├── admin/
            │   │   │   ├── announcements/
            │   │   │   ├── compliance/
            │   │   │   ├── dashboard/
            │   │   │   ├── users/
            │   │   │   └── workspaces/
            │   │   ├── auth/
            │   │   ├── budgets/
            │   │   ├── categories/
            │   │   ├── dashboard/
            │   │   ├── gdpr/
            │   │   ├── legal/
            │   │   ├── notifications/
            │   │   ├── realtime/
            │   │   ├── savingGoals/
            │   │   ├── transactions/
            │   │   └── workspaces/
            │   ├── index.css
            │   ├── lib/
            │   └── main.tsx
            ├── tsconfig.app.json
            ├── tsconfig.json
            ├── tsconfig.node.json
            └── vite.config.ts

```

Local configuration files (`srcs/.env` and `secrets/`) are intentionally excluded from the tracked source layout.
