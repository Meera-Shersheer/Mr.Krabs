
import { createContext } from "react";
import type {
  AuthResponse,
  LoginResponse,
  LoginDto,
  CreateUserDto,
  TwoFactorSetupRequiredResponse,
} from "./types";

export type User = Omit<AuthResponse, "token">;

interface AuthContextValue {
  user: User | null;
  isInitializing: boolean;
  login: (dto: LoginDto) => Promise<LoginResponse>;
  register: (dto: CreateUserDto) => Promise<string>;
  logout: () => Promise<void>;
  completeExternalLogin: (response: AuthResponse) => void;
  enrollmentToken: string | null;
  enrollmentEmail: string | null;
  beginTwoFactorSetup: (response: TwoFactorSetupRequiredResponse) => void;
  clearTwoFactorSetup: () => void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);
