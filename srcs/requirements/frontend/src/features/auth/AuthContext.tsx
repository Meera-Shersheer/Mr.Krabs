
import { useEffect, useState } from "react";
import type { ReactNode } from "react";
import { useNavigate } from "react-router-dom";
import { authService } from "./authService";
import { tokenStorage } from "./tokenStorage";
import { AuthContext } from "./authContext";
import type { User } from "./authContext";
import type {
  AuthResponse,
  LoginDto,
  LoginResponse,
  CreateUserDto,
  TwoFactorSetupRequiredResponse,
} from "./types";

const SESSION_HINT_KEY = "ft-session-hint";

let sessionRestorePromise: Promise<AuthResponse> | null = null;

function requestSessionRestore(): Promise<AuthResponse> {
  if (!sessionRestorePromise) {
    sessionRestorePromise = authService.refresh().finally(() => {
      sessionRestorePromise = null;
    });
  }

  return sessionRestorePromise;
}


export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [isInitializing, setIsInitializing] = useState(true);
  const [enrollment, setEnrollment] = useState<{
    token: string;
    email: string;
  } | null>(null);

  const beginTwoFactorSetup = (
    response: TwoFactorSetupRequiredResponse
  ) => {
    setEnrollment({
      token: response.enrollmentToken,
      email: response.email,
    });
  };

  const clearTwoFactorSetup = () => {
    setEnrollment(null);
  };

  const saveSession = (response: AuthResponse) => {
    const { token, ...userInfo } = response;

    tokenStorage.set(token);
    setUser(userInfo);
    sessionStorage.setItem(SESSION_HINT_KEY, "1");
  };

  const login = async (dto: LoginDto): Promise<LoginResponse> => {
    const response = await authService.login(dto);

    if ("token" in response) {
      saveSession(response);
    }

    if ("requiresTwoFactorSetup" in response) {
      beginTwoFactorSetup(response);
    }

    return response;
  };

  const register = async (dto: CreateUserDto) => {
    const response = await authService.register(dto);
    return response.message;
  };

  const logout = async () => {
    tokenStorage.clear();
    setUser(null);
    setEnrollment(null);
    sessionStorage.removeItem(SESSION_HINT_KEY);

    try {
      await authService.logout();
    } catch {
      // The frontend session is already cleared.
    }
  };

  useEffect(() => {
    let isMounted = true;

    const initializeSession = async () => {
      if (!sessionStorage.getItem(SESSION_HINT_KEY)) {
        setIsInitializing(false);
        return;
      }

      try {
        const response = await requestSessionRestore();

        if (isMounted) {
          saveSession(response);
        }
      } catch {
        tokenStorage.clear();
        sessionStorage.removeItem(SESSION_HINT_KEY);

        if (isMounted) {
          setUser(null);
        }
      } finally {
        if (isMounted) {
          setIsInitializing(false);
        }
      }
    };

    void initializeSession();

    return () => {
      isMounted = false;
    };
  }, []);


  useEffect(() => {
    const handleForcedLogout = () => {
      tokenStorage.clear();
      setUser(null);
      setEnrollment(null);
    };

    window.addEventListener("auth:logout", handleForcedLogout);

    return () => {
      window.removeEventListener("auth:logout", handleForcedLogout);
    };
  }, []);

  return (
    <AuthContext.Provider
      value={{
        user,
        isInitializing,
        login,
        register,
        logout,
        completeExternalLogin: saveSession,
        enrollmentToken: enrollment?.token ?? null,
        enrollmentEmail: enrollment?.email ?? null,
        beginTwoFactorSetup,
        clearTwoFactorSetup,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}
