import { createContext } from "react";
import type { AuthResponse, LoginResponse, LoginDto, CreateUserDto } from "./types";

export type User = Omit<AuthResponse, "token" | "refreshToken">;

interface AuthContextValue {
  user: User | null;
  login: (dto: LoginDto) => Promise<LoginResponse>;
  register: (dto: CreateUserDto) => Promise<string>;
  logout: () => Promise<void>;
  completeExternalLogin: (response: AuthResponse) => void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);