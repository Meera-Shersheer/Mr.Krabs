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

export interface GoogleLoginDto {
  password?: string;
  twoFactorCode?: string;
  recoveryCode?: string;
}

export interface GoogleLinkRequiredResponse {
  requiresAccountLink: true;
}


export interface TwoFactorRequiredResponse {
  requiresTwoFactor: true;
}

export interface TwoFactorSetupRequiredResponse {
  requiresTwoFactorSetup: true;
  enrollmentToken: string;
  email: string;
}

export interface TwoFactorSetupDto {}

export interface TwoFactorSetupResponse {
  sharedKey: string;
}

export interface TwoFactorEnableDto {
  twoFactorCode: string;
}

export interface TwoFactorEnableResponse {
  recoveryCodes: string[];
  session: AuthResponse;
}

export type LoginResponse = | AuthResponse | TwoFactorRequiredResponse | TwoFactorSetupRequiredResponse;

export type GoogleCompletionResponse =  | AuthResponse | TwoFactorRequiredResponse | TwoFactorSetupRequiredResponse | GoogleLinkRequiredResponse;