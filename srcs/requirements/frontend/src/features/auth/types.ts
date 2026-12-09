// Backend: CreateUserDto (what you send to sign up)
export interface CreateUserDto {
  email: string;
  password: string;
}

// Backend: LoginDto (what you send to log in)
export interface LoginDto {
  email: string;
  password: string;
  twoFactorCode?: string;
  recoveryCode?: string;
}

// Backend: AuthResponseDto (what the backend sends back)
export interface AuthResponse {
  token: string;
  id: string;
  email: string;
  username: string;
  refreshToken: string;
  roles: string[];
}

export interface RegisterResponse {
  message: string;
}

export interface ConfirmEmailResponse {
  message: string;
}

export interface ResendConfirmationResponse {
  message: string;
}

export interface ForgotPasswordDto {
  email: string;
}

export interface ResetPasswordDto {
  email: string;
  token: string;
  newPassword: string;
}

export interface PasswordResetResponse {
  message: string;
}

export interface TwoFactorRequiredResponse {
  requiresTwoFactor: true;
}

export interface TwoFactorSetupDto {
  password: string;
}

export interface TwoFactorSetupResponse {
  sharedKey: string;
}

export interface TwoFactorEnableDto {
  password: string;
  twoFactorCode: string;
}

export interface TwoFactorEnableResponse {
  recoveryCodes: string[];
}

export type LoginResponse = AuthResponse | TwoFactorRequiredResponse;

export interface GoogleLoginDto {
  password?: string;
  twoFactorCode?: string;
  recoveryCode?: string;
}

export interface GoogleLinkRequiredResponse {
  requiresAccountLink: true;
}

export type GoogleCompletionResponse =  | AuthResponse  | TwoFactorRequiredResponse  | GoogleLinkRequiredResponse;