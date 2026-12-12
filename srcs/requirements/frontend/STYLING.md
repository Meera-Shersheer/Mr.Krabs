# Mr. Krab$ Styling Guide

This document explains how the visual design system for the Mr. Krab$ financial
tracker is built, how to use it, and which brand assets are available.

The short version:

- **Tailwind CSS v4** does all of the styling. There are no CSS modules and no
  hand-written component stylesheets.
- Design tokens live in **`src/index.css`** inside a Tailwind `@theme` block.
- Reusable UI lives in **`src/components/ui/`**.
- Brand names, taglines and asset URLs live in **`src/lib/brand.ts`**.
- Colour carries meaning: **green = go / income / safe**, **red = stop /
  destructive / expense**, **amber = warning**, **blue = information**,
  **gold = Mr. Krab$ brand moments**.

---

## 1. How the CSS is created

### 1.1 Tailwind v4, no config file

The frontend uses Tailwind CSS v4 with the official Vite plugin.

`vite.config.ts`:

```ts
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

export default defineConfig({
  plugins: [react(), tailwindcss()],
});
```

`src/index.css` starts with:

```css
@import "tailwindcss";
```

Tailwind v4 scans the source files automatically, so there is **no**
`tailwind.config.js` and no `content` array to maintain.

### 1.2 Tokens in `@theme`

The palette, fonts, shadows and radii are declared as CSS-first Tailwind tokens.
Anything declared inside `@theme` becomes a utility — for example
`--color-money-600` creates `bg-money-600`, `text-money-600`,
`border-money-600`, and so on.

```css
@theme {
  --font-sans: "Quicksand", ui-sans-serif, system-ui, sans-serif;
  --font-display: "Fredoka", "Quicksand", ui-sans-serif, sans-serif;

  --color-brand-500: #f4c430;   /* Krusty gold */
  --color-money-600: #0f9d6e;   /* primary / income */
  --color-danger-600: #d92d20;  /* destructive / expense */
  --color-warning-500: #f79009; /* caution */
  --color-info-600: #1570ef;    /* neutral information */
  --color-ink-900: #0e1d35;     /* deep navy text */

  --shadow-card: 0 1px 2px rgb(14 29 53 / 0.06), 0 8px 24px -14px rgb(14 29 53 / 0.14);
  --shadow-float: 0 20px 48px -22px rgb(14 29 53 / 0.45);
  --radius-card: 1.25rem;
}
```

`--radius-card` produces `rounded-card`, `--shadow-card` produces
`shadow-card`, and `--font-display` produces `font-display`.

### 1.3 Base layer

`@layer base` styles the raw HTML elements once, so pages do not need to repeat
the same classes everywhere:

- `body` gets the warm cream background, Quicksand text and a soft gold radial
  glow.
- Headings use Fredoka.
- `input`, `select` and `textarea` get the shared rounded field appearance.
- `input[type="checkbox"]` and `input[type="radio"]` are excluded from the
  text-field styling and use the green accent colour instead.
- Links are green and underlined on hover.
- Keyboard focus uses a green ring on a cream offset.
- `code`, `dl`, `dt`, `dd`, images and horizontal rules get quiet defaults.
- Disabled controls are visibly disabled and buttons show a pointer cursor.

### 1.4 Utility-first components

Reusable components are plain React components with Tailwind classes. A
component that is used on two or more screens is moved into
`src/components/ui/`. There is intentionally **no** `/styleguide` route — this
document is the reference.

`src/lib/cn.ts` is a tiny class-name joiner (no dependency) used when a
component needs conditional classes:

```ts
cn("base", isActive && "active", className);
```

### 1.5 Finding your way around

| What | Where |
| --- | --- |
| Tokens, base element styles | `src/index.css` |
| Brand constants and asset URLs | `src/lib/brand.ts` |
| Class-name helper | `src/lib/cn.ts` |
| Reusable UI primitives | `src/components/ui/Primitives.tsx` |
| Loading skeletons | `src/components/ui/Skeletons.tsx` |
| Pagination | `src/components/ui/Pagination.tsx` |
| App shell and navigation | `src/components/layout/AppLayout.tsx` |
| Guest/auth shell | `src/components/layout/AuthLayout.tsx` |
| Brand SVGs | `src/assets/` |
| Favicon | `public/favicon.svg` (square logo tile) |

---

## 2. Colour conventions

These rules are not decorative. They are part of the product language.

| Meaning | Token family | Used for |
| --- | --- | --- |
| **Encouraged / primary** | `money-*` (green) | Primary buttons, links, income, positive balance, "on track" budgets, progress that is healthy, connected realtime status |
| **Destructive / danger** | `danger-*` (red) | Delete buttons, expenses, overspent budgets, errors, unread notification badge, over-100% progress |
| **Caution** | `warning-*` (amber) | Pending invitations, connecting/reconnecting status, budgets close to their limit |
| **Information** | `info-*` (sky blue) | Neutral highlights, running balance, "Active" saving goals, editing/context badges |
| **Brand / celebration** | `brand-*` (Krusty gold) | Logo frames, gold coins, "Editing" badges, report-period badges, hero accents |
| **Structure / text** | `ink-*` (navy → slate) | Text hierarchy, borders, muted labels, dark auth panel |
| **Paper / warmth** | `sand-*` (cream) | Page background, subtle section fills, footer boundaries |

Practical rules:

1. **Income is always green**, preceded by `+`. **Expenses are always red**,
   preceded by `−`. Use `text-money-700` and `text-danger-600`.
2. A primary action uses the `money` family. A destructive action uses the
   `danger` family. Never use red for a normal "Save" action.
3. Never encode state with colour alone — pair it with a word, a sign, or an
   icon. Badges always contain text such as "Overspent" or "On track".
4. Gold is for brand moments and highlights, not for body text.
5. No dark mode. The app is a single warm, light theme.

### Chart colours

Recharts needs literal colour values rather than CSS variables. The hex values
in `src/features/dashboard/DashboardCharts.tsx` mirror the tokens:

- Income `#0f9d6e` (money-600)
- Expenses `#d92d20` (danger-600)
- Running balance `#1570ef` (info-600)
- Category palette: blue, green, gold, red, violet, amber, teal, pink, slate.

Keep the chart constants in sync with `index.css` if a token changes.

---

## 3. Typography

- **Fredoka** (`font-display`) — headings, logo text, figure captions.
- **Quicksand** (`font-sans`) — everything else, including numbers.

Both fonts are loaded from Google Fonts in `index.html`. Amounts use
`tabular-nums` so columns of money line up.

---

## 4. Reusable components

All of these are exported from `src/components/ui/Primitives.tsx`.

### 4.1 Button

```tsx
<Button type="submit" isLoading={isSaving}>Save changes</Button>
<Button variant="secondary">Cancel</Button>
<Button variant="danger" size="sm">Delete</Button>
<Button variant="ghost" size="sm">Dismiss</Button>
```

| Prop | Values | Notes |
| --- | --- | --- |
| `variant` | `primary` (default), `secondary`, `danger`, `ghost` | Primary is green |
| `size` | `sm`, `md` (default), `lg` | |
| `isLoading` | boolean | Shows a spinner, sets `aria-busy`, disables |

`type` defaults to `"button"` so a button never submits a form by accident.

### 4.2 Card

```tsx
<Card>…</Card>
<Card padding="none">…</Card>
<Card padding="sm">…</Card>
<Card padding="lg">…</Card>
```

`padding` is `none | sm | md | lg` (default `md`). Use `padding="none"` when the
card directly contains a divided list, and use `padding="lg"` for auth cards.

### 4.3 PageHeader

```tsx
<PageHeader
  title="Transactions"
  description="Workspace · Track every dollar in and out."
  actions={<Badge tone="neutral">{total} total</Badge>}
/>
```

Stacks vertically on mobile and aligns actions to the right from `sm` upward.

### 4.4 Badge

```tsx
<Badge tone="success">On track</Badge>
<Badge tone="danger">Overspent</Badge>
<Badge tone="warning">Pending</Badge>
<Badge tone="info">Active</Badge>
<Badge tone="gold">Editing</Badge>
<Badge tone="neutral">3 members</Badge>
```

### 4.5 Alert

```tsx
<Alert tone="error">Could not save the transaction.</Alert>
<Alert tone="success" title="Saved">Your changes are live.</Alert>
<Alert tone="warning">Create a category first.</Alert>
<Alert tone="info">Refreshing report…</Alert>
```

Errors default to `role="alert"`; other tones default to `role="status"`. Keep
existing `role="alert"` behaviour when replacing markup.

### 4.6 Field, Input, Select, Textarea

```tsx
<Field label="Email" htmlFor="email" hint="We never share it." required>
  <Input id="email" type="email" autoComplete="email" />
</Field>

<Field label="Category" htmlFor="category">
  <Select id="category">…</Select>
</Field>

<Field label="Reset token" htmlFor="token">
  <Textarea id="token" rows={4} />
</Field>
```

`Field` renders the `<label>`, the optional required mark, the control, and
either an error or a hint. **Always keep the existing `id` / `htmlFor` pair.**
The base input styling comes from `index.css`, so controls do not need repeated
field classes.

### 4.7 Spinner

```tsx
<Spinner className="h-5 w-5 text-money-600" />
```

Uses `currentColor`, so it inherits the surrounding text colour.

### 4.8 EmptyState

```tsx
<EmptyState
  title="No transactions match these filters"
  description="Try clearing the filters or add your first transaction."
  image={BRAND_ASSETS.coin}
  action={<Button>Clear filters</Button>}
/>
```

Uses a dashed border and the cream background. Images are lazy-loaded; pass
`imageAlt` only when the image is meaningful, otherwise it is hidden from
assistive technology.

### 4.9 ProgressBar

```tsx
<ProgressBar value={usage} label="Monthly usage" tone="auto" />
```

- `value` is clamped to 0–100.
- `tone="auto"` is green below 80%, amber from 80%, red at 100% or more.
- Exposes `role="progressbar"` with `aria-valuemin`, `aria-valuemax`,
  `aria-valuenow` and an accessible label.

### 4.10 StatCard

```tsx
<StatCard label="Income" value={formatMoney(total)} tone="success" icon={BRAND_ASSETS.coin} />
<StatCard label="Expenses" value={formatMoney(total)} tone="danger" icon={BRAND_ASSETS.clawSmall} />
```

Used on the dashboard summary. Tones: `success | danger | info | gold | neutral`.
The icon is decorative (`alt=""`, `aria-hidden`).

### 4.11 Modal

```tsx
<Modal open={isCreating} title="New workspace" onClose={() => setIsCreating(false)}>
  <WorkspaceForm onSubmit={handleCreate} onCancel={close} />
</Modal>
```

Closes on Escape and on backdrop click, locks body scroll while open, and uses
`role="dialog"` with `aria-modal`.

### 4.12 Pagination

`src/components/ui/Pagination.tsx` is the single pagination control for all list
pages. It shows the current range, a page-size selector, and First / Previous /
Next / Last buttons. Keep the existing `pagination-page-size` id.

---

## 5. Loading skeletons

`src/components/ui/Skeletons.tsx` contains:

| Component | Use |
| --- | --- |
| `Skeleton` | One grey shimmer block |
| `SkeletonText` | A paragraph of lines |
| `SkeletonCard` | A stat/metric card placeholder |
| `SkeletonList` | Rows with avatar, two text lines and an action block |
| `SkeletonChart` | Chart title plus chart area |
| `PageSkeleton` | Header, summary card, optional filter card, list |
| `DashboardSkeleton` | Optional header, five stat cards, three charts |
| `AuthSkeleton` | Split-screen auth layout |
| `AppShellSkeleton` | Header plus page skeleton for route initialisation |

Guidelines:

- Use skeletons **instead of** "Loading..." text for content areas.
- Skeletons are `aria-hidden`; the wrapping region owns `role="status"` and a
  `sr-only` label such as "Loading dashboard…".
- Animations respect `motion-reduce`.
- Keep lists shaped like their loaded content to avoid layout shift. The list
  pages use `SkeletonList`; the dashboard uses stat and chart skeletons.

---

## 6. Layouts and responsiveness

### 6.1 App shell (`AppLayout`)

- Sticky cream header with a translucent blur.
- Brand block, realtime status, user chip and logout in the header.
- Workspace switcher strip below the header.
- Horizontally scrollable pill navigation; the active pill is green.
- Page container: `max-w-7xl`, `px-4` → `sm:px-6` → `lg:px-8`.
- Footer with the brand tagline.
- Floating notification bell, bottom-right, with an unread count.

### 6.2 Auth shell (`AuthLayout`)

- On large screens: deep navy brand panel (logo, Mr. Krabs hero, flowers,
  security note) on the left, form card on the right.
- Below `lg`: the brand panel is hidden and a compact logo appears above the
  card.
- All decorative images are `aria-hidden` and lazy-loaded.

### 6.3 Responsive rules

- Mobile first: base classes target phones, `sm:` ≥ 640px, `lg:` ≥ 1024px,
  `xl:` ≥ 1280px.
- Every page header stacks on mobile and aligns horizontally on `sm`.
- Filter grids: 1 column → `sm:grid-cols-2` → `lg:grid-cols-3` or `4`.
- Lists become rows from `sm` upward; on mobile, content and actions stack.
- Long labels truncate (`truncate`) or wrap (`break-words`); they never push
  buttons off-screen.
- Tappable controls are at least ~40px tall on mobile (`size="md"`).
- Decorative brand art is hidden or shrunk on small screens.
- Floating UI is measured against the viewport: the notification panel is
  inset `1rem` on phones and capped at `70dvh` with its own scroll area; from
  `sm` it anchors above the bell at `22rem` wide.
- Dialogs never exceed the viewport: `max-h-[calc(100dvh-2rem)]` plus internal
  scrolling keeps long forms reachable on short screens.
- Round profile frames use `BRAND_ASSETS.avatar` with `object-contain`, so the
  square crop fits the circle instead of zooming into the portrait.

---

## 7. Brand assets

All files live in `src/assets/` and are imported through `src/lib/brand.ts` so
Vite fingerprints and bundles them. Never hard-code `/brand/...` paths.

```tsx
import { BRAND_ASSETS, BRAND_FLOWERS } from "../../lib/brand";

<img src={BRAND_ASSETS.coin} alt="" aria-hidden="true" />
```

### 7.1 `BRAND_ASSETS`

| Key | File | Description | Where it is used |
| --- | --- | --- | --- |
| `logo` | `logo.svg` | Mr. Krab$ logo mark | Header, auth panel, favicon source |
| `claw` / `clawSmall` / `clawLarge` | `claw_l.svg`, `claw_s.svg`, `claw_xl.svg` | Red crab claw with gold coins | Expense stat card, invitations empty state, auth decoration |
| `profile` | `profile.svg` | Mr. Krabs portrait headshot | Empty states, workspace summary |
| `avatar` | `profile-avatar.png` | Square avatar crop of the same headshot | Round profile frames (header, member lists) |
| `coin` | `coin.svg` | Glossy gold coin ($ glyph) | Income stat, transaction empty state, notifications empty state |
| `dollarBill` | `dollar.svg` | Green Krusty dollar bill | Categories empty state, balance stat |
| `dollarFrame` | `dollarframe.svg` | Framed Krusty dollar | Budgets empty state, invitation cards, auth decoration |
| `savingsIcon` | `savings.svg` | Painted savings jar | Savings stat card |
| `analytics` | `analytics.svg` | Painted growth chart | Dashboard empty state |
| `security` | `security.svg` | Shield with anchor | Auth privacy note |
| `savingsJar` | `wuv1avvsh8mvc7u472.svg` | Money-filled jar | Saving goals empty state, available-to-spend stat |
| `hero` | `mrkrabs_xl.svg` | Large standing Mr. Krabs | Auth hero, workspace summary |
| `mascot` | `mrkrabs2.svg` | Mr. Krabs mascot | Available for large brand moments |
| `mascotTall` | `mkkrabs_l.svg` | Tall Mr. Krabs | Available for tall panels |
| `mascotWide` | `mrkrab2_l.svg` | Wide Mr. Krabs | Available for banners |

### 7.2 `BRAND_FLOWERS`

| Key | File | Description |
| --- | --- | --- |
| `blue` | `flowerblue.svg` | Blue SpongeBob-style flower |
| `orange` | `flowerorange.svg` | Orange flower |
| `purple` | `flowerpurple.svg` | Purple flower |
| `yellow` | `floweryellow.svg` | Yellow flower |

Flowers are atmosphere only. They are absolutely positioned, `aria-hidden`,
lazy-loaded, clipped by `overflow-hidden`, and never placed behind text.

### 7.3 Asset rules

1. Use assets from `src/assets/` via `brand.ts` — never absolute `/brand/*`
   URLs.
2. Decorative images get `alt=""` and `aria-hidden="true"`.
3. Informative images get a real `alt` and no `aria-hidden`.
4. Loading is `lazy` for everything below the fold.
5. The heavy art is limited to auth screens, empty states and brand moments —
   not repeated inside every list row (small icons like `coin` are the
   exception).
6. Keep the aspect ratio with `object-contain`; do not stretch SVGs.

---

## 8. Screen coverage

Every screen is styled with the same system:

- **Auth:** login, sign-up, forgot password, reset password, confirm email,
  two-factor setup, Google callback.
- **Dashboard:** filters, five stat cards, charts, activity insights, export
  actions.
- **Lists:** transactions, categories, budgets, saving goals — page header,
  form card, filter card, alerts, list/empty state and pagination.
- **Nested UI:** saving-goal contributions.
- **Workspace:** overview, members, sent invitations, danger zone.
- **Notifications:** bell dropdown and the full notifications page.
- **Invitations:** received workspace invitations.
- **Route states:** app-shell skeleton, page skeleton, workspace loading/error,
  profile 2FA flow.

When you add a screen:

1. Wrap the page in a `space-y-6` container.
2. Start with `PageHeader`.
3. Put forms and filters in `Card`s.
4. Use `Alert` for errors and status messages.
5. Use `SkeletonList` / `PageSkeleton` while loading.
6. Use `EmptyState` when a list is empty.
7. Use `Pagination` for every paged list.
8. Reach for brand art at most once or twice per screen.

---

## 9. Accessibility and interaction

- **Labels:** every control keeps its `htmlFor` / `id` pair; `Field` renders the
  label, so do not add a second one.
- **Focus:** interactive elements show a green focus ring. Do not remove it.
- **Semantics:** buttons use `<button type="button">` unless they submit.
- **Live feedback:** errors use `role="alert"`; status messages use
  `role="status"` with polite announcements.
- **Skeletons:** the visual blocks are hidden from screen readers; a text status
  announces loading.
- **Colour independence:** every coloured state has a text label.
- **Motion:** skeleton shimmer is disabled under `prefers-reduced-motion`.
- **Dialogs:** Escape closes the dialog, clicking the backdrop closes it, and
  page scroll is locked while it is open.
- **Images:** decorative art is skipped by screen readers; meaningful images
  have real alt text.

---

## 10. Do and don't

**Do**

- Use `money-*` for primary actions and income.
- Use `danger-*` for destructive actions and expenses.
- Use `Card`, `Button`, `Field`, `Alert`, `EmptyState`, `SkeletonList` and
  `Pagination` instead of rebuilding them.
- Keep numbers in `tabular-nums`.
- Test at ~375px, ~768px and ~1280px widths.
- Keep IDs, handlers, validation, API calls and route structure untouched when
  restyling.

**Don't**

- Don't add a `tailwind.config.js`; use `@theme` in `index.css`.
- Don't hard-code hex values in components — use tokens. Charts are the only
  exception because Recharts requires literals.
- Don't use red for a primary "Save" button.
- Don't add a `/styleguide` route; update this document instead.
- Don't put the large brand art in every card or table row.
- Don't override `Card` padding with `p-*`; use its `padding` prop.
- Don't add dark-mode variants; the product is intentionally one warm theme.
- Don't remove existing `role="alert"` or `data-pdf-section` attributes.

---

## 11. Quick checklist for a new component

1. Is it used in more than one place? If yes, put it in
   `src/components/ui/Primitives.tsx`.
2. Does it need conditional classes? Use `cn`.
3. Does it express money direction or risk? Use the correct colour family and
   add a text label.
4. Does it load content? Provide a skeleton and an empty state.
5. Is it keyboard reachable and labelled? Add the focus ring and ARIA only
   where native semantics are not enough.
6. Does it look right at 375px, 768px and 1280px?
7. Run `npm run build` and `npm run lint`.
