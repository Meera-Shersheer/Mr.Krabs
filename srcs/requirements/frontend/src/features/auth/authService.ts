import { http } from "../../api/http";
import type {
  CreateUserDto,
  LoginDto,
  RegisterResponse,
  ConfirmEmailResponse,
  ResendConfirmationResponse,
  ForgotPasswordDto,
  ResetPasswordDto,
  PasswordResetResponse,
  LoginResponse,
  GoogleLoginDto,
  GoogleCompletionResponse,
  TwoFactorSetupResponse,
  TwoFactorEnableDto,
  TwoFactorEnableResponse,
  AuthResponse,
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

  googleComplete: (dto: GoogleLoginDto = {}) =>
    http<GoogleCompletionResponse>("/auth/google/complete", {
      method: "POST",
      body: JSON.stringify(dto),
      credentials: "include",
    }),

  refresh: () =>
    http<AuthResponse>("/auth/refresh", {
      method: "POST",
      headers: {
        "X-CSRF-Protection": "1",
      },
    }),

  logout: () =>
    http<void>("/auth/logout", {
      method: "POST",
      headers: {
        "X-CSRF-Protection": "1",
      },
    }),

  setupTwoFactor: (enrollmentToken: string) =>
    http<TwoFactorSetupResponse>( "/auth/2fa/setup",
      {
        method: "POST",
        body: JSON.stringify({}),
      },
      enrollmentToken
    ),

  enableTwoFactor: ( enrollmentToken: string, dto: TwoFactorEnableDto) =>
    http<TwoFactorEnableResponse>( "/auth/2fa/enable",
      {
        method: "POST",
        body: JSON.stringify(dto),
      },
      enrollmentToken
    ),



};
