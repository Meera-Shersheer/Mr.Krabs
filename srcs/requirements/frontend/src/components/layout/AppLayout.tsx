
import { Outlet } from "react-router-dom";
import { Header } from "../../features/auth/Header";

export function AppLayout() {
  return (
    <>
      <Header />
      <main>
        <Outlet />
      </main>
    </>
  );
}
