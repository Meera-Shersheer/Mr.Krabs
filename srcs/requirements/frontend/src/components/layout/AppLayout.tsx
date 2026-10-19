import { Outlet } from 'react-router-dom'
import { Button } from '../ui/Primitives'
import { useAuth } from '../../context/AuthContext'

/**
 * Minimal shell for authenticated pages. Replace with nav sidebar, header,
 * etc. as the app grows — the auth guard in App.tsx wraps this component.
 */
export function AppLayout() {
  const { session, signOut } = useAuth()

  return (
    <div className="app-shell">
      <header className="app-topbar">
        <strong className="app-topbar__brand">Mr. Krab$</strong>
        <div className="app-topbar__user">
          {session?.user ? (
            <>
              <span className="app-topbar__name">{session.user.name}</span>
              <Button variant="outline" onClick={signOut}>
                Log out
              </Button>
            </>
          ) : null}
        </div>
      </header>
      <main className="app-main">
        <Outlet />
      </main>
    </div>
  )
}
