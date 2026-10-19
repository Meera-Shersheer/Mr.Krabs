import { useAuth } from '../context/AuthContext'

export function DashboardPage() {
  const { session } = useAuth()

  return (
    <div className="dashboard">
      <h1>Dashboard</h1>
      <p>
        You are logged in as <strong>{session?.user.name}</strong> ({session?.user.email}), role{' '}
        <code>{session?.user.role}</code>.
      </p>
      <p>Build your real dashboard content here.</p>
    </div>
  )
}

export default DashboardPage
