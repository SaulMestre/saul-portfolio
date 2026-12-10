"use client";

import { createContext, useContext } from "react";
import type { Locale } from "../../localization/messages";

export type AdminSessionContextValue = {
  apiBaseUrl: string;
  locale: Locale;
  requestToken: string | null;
};

const AdminSessionContext = createContext<AdminSessionContextValue | null>(null);

export const AdminSessionProvider = AdminSessionContext.Provider;

export function useAdminSession(): AdminSessionContextValue {
  const session = useContext(AdminSessionContext);
  if (!session) {
    throw new Error("Admin session context is required.");
  }

  return session;
}
