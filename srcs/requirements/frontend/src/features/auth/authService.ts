import { http } from "../../api/http";
import type { CreateUserDto, LoginDto, AuthResponse, RegisterResponse } from "./types";

export const authService = {
  register: (dto: CreateUserDto) =>
    http<RegisterResponse>("/auth/register", {
      method: "POST",
      body: JSON.stringify(dto),
    }),

  login: (dto: LoginDto) =>
    http<AuthResponse>("/auth/login", {
      method: "POST",
      body: JSON.stringify(dto),
    }),
};