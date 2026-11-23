import { createContext, useContext, useEffect, useState } from "react";
import type { ReactNode } from "react";
import { authService } from "./authService";
import { tokenStorage } from "./tokenStorage";
import type { AuthResponse, LoginDto, CreateUserDto } from "./types";

type User = Omit<AuthResponse, "token">;

interface AuthContextValue {
	user: User | null;
	login: (dto: LoginDto) => Promise<void>;
	register: (dto: CreateUserDto) => Promise<void>;
	logout: () => void;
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

	const login = async (dto: LoginDto) => {
		const response = await authService.login(dto);
		saveSession(response);
	};

	const register = async (dto: CreateUserDto) => {
		// The register endpoint only returns a message, so log in afterwards to
		// obtain the JWT that every protected endpoint needs.
		await authService.register(dto);
		await login({ email: dto.email, password: dto.password });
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
		<AuthContext.Provider value={{ user, login, register, logout }}>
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