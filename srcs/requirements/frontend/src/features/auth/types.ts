export interface CreateUserDto {
	email: string;
	password: string;
}

export interface LoginDto {
	email: string;
	password: string;
}

export interface AuthResponse {
	token: string;
	id: string;
	email: string;
	username: string;
}

export interface RegisterResponse {
	message: string;
}