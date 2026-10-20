export interface User {
  id: string
  name: string
  email: string
  role: 'user' | 'admin'
  avatarUrl?: string
}

export interface AuthSession {
  token: string
  user: User
}

export interface SignupInput {
  fullName: string
  email: string
  password: string
}
