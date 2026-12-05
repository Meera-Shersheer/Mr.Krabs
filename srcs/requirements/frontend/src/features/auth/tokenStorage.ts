const TOKEN_KEY = "token";
const REFRESH_TOKEN_KEY = "refreshToken";

export interface SessionTokens {
  accessToken: string;
  refreshToken: string;
}

export const tokenStorage = {
  get: () => localStorage.getItem(TOKEN_KEY),

  getRefresh: () => localStorage.getItem(REFRESH_TOKEN_KEY),

  set: (accessToken: string, refreshToken: string) => {
    localStorage.setItem(TOKEN_KEY, accessToken);
    localStorage.setItem(REFRESH_TOKEN_KEY, refreshToken);
  },

  setRefresh: (refreshToken: string) =>
  localStorage.setItem(REFRESH_TOKEN_KEY, refreshToken),

  clear: () => {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(REFRESH_TOKEN_KEY);
  },

  getSession: (): SessionTokens | null => {
    const accessToken = localStorage.getItem(TOKEN_KEY);
    const refreshToken = localStorage.getItem(REFRESH_TOKEN_KEY);

    if (!accessToken || !refreshToken) {
      return null;
    }

    return { accessToken, refreshToken };
  },

};