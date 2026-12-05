import { http } from "../../api/http";
import type {
  CreateUserDto,
  LoginDto,
  AuthResponse,
  RegisterResponse,
  ConfirmEmailResponse,
  ResendConfirmationResponse,
  ForgotPasswordDto,
  ResetPasswordDto,
  PasswordResetResponse,
  LoginResponse,
} from "./types";


export const authService = {
  register: (dto: CreateUserDto) =>
    http<RegisterResponse>("/auth/register", {
      method: "POST",
      body: JSON.stringify(dto),
    }),

  login: (dto: LoginDto) =>
    http<LoginResponse>("/auth/login", {
      method: "POST",
      body: JSON.stringify(dto),
    }),
    
  confirmEmail: (userId: string, token: string) =>
    http<ConfirmEmailResponse>("/auth/confirm-email", {
      method: "POST",
      body: JSON.stringify({ userId, token }),
    }),

  resendConfirmation: (email: string) =>
    http<ResendConfirmationResponse>("/auth/resend-confirmation", {
      method: "POST",
      body: JSON.stringify({ email }),
    }),
  forgotPassword: (dto: ForgotPasswordDto) =>
    http<PasswordResetResponse>("/auth/forgot-password", {
    method: "POST",
    body: JSON.stringify(dto),
  }),

  resetPassword: (dto: ResetPasswordDto) =>
    http<PasswordResetResponse>("/auth/reset-password", {
    method: "POST",
    body: JSON.stringify(dto),
  }),
};