import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import App from "./App";
import { AuthProvider } from "./features/auth/AuthContext";
import { NotificationsProvider } from "./features/notifications/NotificationsContext";
import { WorkspaceProvider } from "./features/workspaces/WorkspaceContext";

createRoot(document.getElementById("root")!).render(
	<StrictMode>
		<BrowserRouter>
			<AuthProvider>
				<WorkspaceProvider>
					<NotificationsProvider>
						<App />
					</NotificationsProvider>
				</WorkspaceProvider>
			</AuthProvider>
		</BrowserRouter>
	</StrictMode>
);
