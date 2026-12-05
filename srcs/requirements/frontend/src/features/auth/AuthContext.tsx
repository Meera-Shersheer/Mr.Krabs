import { createContext, useContext, useEffect, useState } from "react";
import type { ReactNode } from "react";
import { authService } from "./authService";
import { tokenStorage } from "./tokenStorage";
import type {
  AuthResponse,
  LoginDto,
  LoginResponse,
  CreateUserDto,
} from "./types";

type User = Omit<AuthResponse, "token" | "refreshToken">;

interface AuthContextValue {
  user: User | null;
  login: (dto: LoginDto) => Promise<LoginResponse>;
  register: (dto: CreateUserDto) => Promise<string>;
  logout: () => Promise<void>;
  completeExternalLogin: (response: AuthResponse) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

const USER_KEY = "user";

function loadSavedUser(): User | null {
  const saved = localStorage.getItem(USER_KEY);

  if (!saved || !tokenStorage.get()) {
    return null;
  }

  try {
    const parsed = JSON.parse(saved) as User & {
      refreshToken?: string;
    };

    // Migrate the refresh token from the old user object.
    if (parsed.refreshToken && !tokenStorage.getRefresh()) {
      tokenStorage.setRefresh(parsed.refreshToken);
    }

    const userInfo = { ...parsed };
    delete userInfo.refreshToken;

    localStorage.setItem(USER_KEY, JSON.stringify(userInfo));

    return userInfo;
  } catch {
    return null;
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(loadSavedUser);

  const saveSession = (response: AuthResponse) => {
    const { token, refreshToken, ...userInfo } = response;

    tokenStorage.set(token, refreshToken);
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

  const logout = async () => {
    // Capture the credentials before clearing local storage.
    const session = tokenStorage.getSession();

    // Clear the frontend session immediately.
    tokenStorage.clear();
    localStorage.removeItem(USER_KEY);
    setUser(null);

    // Revoke the backend refresh credential as well.
    if (session) {
      try {
        await authService.logout(session);
      } catch {
        // The local session is already cleared.
        // A failed network request must not prevent the user from logging out.
      }
    }
  };

  useEffect(() => {
    const handleForcedLogout = () => {
      tokenStorage.clear();
      localStorage.removeItem(USER_KEY);
      setUser(null);
    };

    window.addEventListener("auth:logout", handleForcedLogout);

    return () => {
      window.removeEventListener("auth:logout", handleForcedLogout);
    };
  }, []);

  return (
    <AuthContext.Provider value={{ user, login, register, logout,
        completeExternalLogin: saveSession, }} > {children}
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