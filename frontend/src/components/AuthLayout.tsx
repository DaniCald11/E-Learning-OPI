import type { ReactNode } from "react";

export function AuthLayout({ children }: { children: ReactNode }) {
  return (
    <section className="school-auth">
      <div className="school-auth-photo" aria-hidden="true" />
      <div className="auth-form-wrap">{children}</div>
    </section>
  );
}
