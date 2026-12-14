import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import App from "./App";
import { AuthProvider } from "./features/auth/AuthContext";
import { NotificationsProvider } from "./features/notifications/NotificationsContext.tsx";
import { WorkspaceProvider } from "./features/workspaces/WorkspaceProvider";

import { HubProvider } from "./features/realtime/HubProvider";

import "./index.css";



createRoot(document.getElementById("root")!).render(
	<StrictMode>
		<BrowserRouter>
			<AuthProvider>
				<HubProvider>
					<WorkspaceProvider>
						<NotificationsProvider>
							<App />
						</NotificationsProvider>
					</WorkspaceProvider>
				</HubProvider>
			</AuthProvider>
		</BrowserRouter>
	</StrictMode>
);
