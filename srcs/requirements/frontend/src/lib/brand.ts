/** Mr. Krab$ brand constants + asset URLs (files live in `public/brand/`). */

export const BRAND_NAME = 'Mr. Krab$'
export const BRAND_TAGLINE = 'Keep Your Money, Krabby Right!'

/** Shared mock/demo identity — rename consistently with mockData + services */
export const DEMO_EMAIL = 'demo@mrkrabs.app'
export const DEMO_ADMIN_EMAIL = 'admin@mrkrabs.app'

export const BRAND_ASSETS = {
  /** The main logo mark */
  logo: '/brand/logo.svg',
  /** Red crab claw clutching gold coins — the main logo mark */
  claw: '/brand/claw.svg',
  /** Mr. Krabs headshot — the default profile picture */
  profile: '/brand/profile.svg',
  /** Big glossy gold coin ($ glyph) */
  coin: '/brand/coin.svg',
  /** Green Krusty dollar bill */
  dollarBill: '/brand/dollar-bill.svg',
  /** Small painted green savings jar */
  savingsJar: '/brand/savings-jar.svg',
  /** Painted growth chart */
  analytics: '/brand/analytics.svg',
  /** Shield with an anchor */
  security: '/brand/security.svg',
  /** Krabby Patty jar stuffed with money */
  pattyJar: '/brand/patty-jar.svg',
  /** Standing Mr. Krabs mascots */
  krabsWave: '/brand/krabs-hero.svg',
  krabsSmile: '/brand/krabs-wave.svg',
} as const

export const BRAND_FLOWERS = {
  blue: '/brand/flower-blue.svg',
  orange: '/brand/flower-orange.svg',
  purple: '/brand/flower-purple.svg',
  yellow: '/brand/flower-yellow.svg',
} as const
