/** Mr. Krab$ brand constants + asset URLs (files live in `src/assets/`). */

import logo from "../assets/logo.svg";
import clawLarge from "../assets/claw_xl.svg";
import clawMedium from "../assets/claw_l.svg";
import clawSmall from "../assets/claw_s.svg";
import coin from "../assets/coin.svg";
import dollar from "../assets/dollar.svg";
import dollarFrame from "../assets/dollarframe.svg";
import analytics from "../assets/analytics.svg";
import savingsIcon from "../assets/savings.svg";
import security from "../assets/security.svg";
import moneyJar from "../assets/wuv1avvsh8mvc7u472.svg";
import mascot from "../assets/mrkrabs2.svg";
import mascotTall from "../assets/mkkrabs_l.svg";
import mascotWide from "../assets/mrkrab2_l.svg";
import hero from "../assets/mrkrabs_xl.svg";
import profile from "../assets/profile.svg";
import avatar from "../assets/profile-avatar.png";
import flowerBlue from "../assets/flowerblue.svg";
import flowerOrange from "../assets/flowerorange.svg";
import flowerPurple from "../assets/flowerpurple.svg";
import flowerYellow from "../assets/floweryellow.svg";

export const BRAND_NAME = 'Mr. Krab$'
export const BRAND_TAGLINE = 'Keep Your Money, Krabby Right!'

/** Shared mock/demo identity — rename consistently with mockData + services */
export const DEMO_EMAIL = 'demo@mrkrabs.app'
export const DEMO_ADMIN_EMAIL = 'admin@mrkrabs.app'

export const BRAND_ASSETS = {
	/** The main logo mark */
	logo,
	/** Red crab claw clutching gold coins */
	claw: clawMedium,
	clawSmall,
	clawLarge,
	/** Mr. Krabs headshot — the default profile picture */
	profile,
	/** Square avatar crop — use inside round profile frames */
	avatar,
	/** Big glossy gold coin ($ glyph) */
	coin,
	/** Green Krusty dollar bill */
	dollarBill: dollar,
	/** Framed Krusty dollar — used as a decorative brand prop */
	dollarFrame,
	/** Small painted green savings jar icon */
	savingsIcon,
	/** Painted growth chart icon */
	analytics,
	/** Shield with an anchor */
	security,
	/** Krabby Patty jar stuffed with money */
	savingsJar: moneyJar,
	/** Standing Mr. Krabs mascots */
	hero,
	mascot,
	mascotTall,
	mascotWide,
} as const

export const BRAND_FLOWERS = {
	blue: flowerBlue,
	orange: flowerOrange,
	purple: flowerPurple,
	yellow: flowerYellow,
} as const
