// Backend: CreateUserDto (what you send to sign up)
export interface CreateUserDto {
	email: string;
	password: string;
}

// Backend: LoginDto (what you send to log in)
export interface LoginDto {
	email: string;
	password: string;
}

// Backend: AuthResponseDto (what the backend sends back on login)
export interface AuthResponse {
	token: string;
	id: string;
	email: string;
	username: string;
}

// Backend: POST /auth/register only returns a message, not a token.
export interface RegisterResponse {
	message: string;
}