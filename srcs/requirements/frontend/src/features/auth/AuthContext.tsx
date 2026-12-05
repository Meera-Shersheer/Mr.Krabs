import { createContext, useContext, useEffect, useState } from "react";
import type { ReactNode } from "react";
import { authService } from "./authService";
import { tokenStorage } from "./tokenStorage";
import type { AuthResponse, LoginDto, LoginResponse, CreateUserDto } from "./types";

type User = Omit<AuthResponse, "token">;

interface AuthContextValue {
  user: User | null;
  login: (dto: LoginDto) => Promise<LoginResponse>;
  register: (dto: CreateUserDto) => Promise<string>;
  logout: () => void;
  completeExternalLogin: (response: AuthResponse) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

const USER_KEY = "user";

function loadSavedUser(): User | null {
  const saved = localStorage.getItem(USER_KEY);
  if (!saved || !tokenStorage.get()) return null;
  try {
    return JSON.parse(saved) as User;
  } catch {
    return null;
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(loadSavedUser);

  const saveSession = (response: AuthResponse) => {
    const { token, ...userInfo } = response;
    tokenStorage.set(token);
    localStorage.setItem(USER_KEY, JSON.stringify(userInfo));
    setUser(userInfo);
  };

  const login = async (dto: LoginDto): Promise<LoginResponse> => {
    const response = await authService.login(dto);
  
    if ("token" in response) {
      saveSession(response);
    }
  
    return response;
  };

  const register = async (dto: CreateUserDto) => {
    const response = await authService.register(dto);
    return response.message;
  };

  const logout = () => {
    tokenStorage.clear();
    localStorage.removeItem(USER_KEY);
    setUser(null);
  };

  // If http.ts reports an expired token, log the user out
  useEffect(() => {
    const handleForcedLogout = () => {
      localStorage.removeItem(USER_KEY);
      setUser(null);
    };
    window.addEventListener("auth:logout", handleForcedLogout);
    return () => window.removeEventListener("auth:logout", handleForcedLogout);
  }, []);

  return (
<AuthContext.Provider
  value={{ user, login, register, logout, completeExternalLogin: saveSession }}>
        {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error("useAuth must be used inside <AuthProvider>");
  }
  return context;
}