export type ProjectMessages = {
  heading: string;
  empty: string;
  open: string;
  back: string;
  close: string;
  detail: string;
  loading: string;
  error: string;
  retry: string;
  technologies: string;
  visit: string;
};

// Kept apart from the website copy so that the embedded MCP view bundles only what it renders.
export const projectMessages: Record<"en" | "es", ProjectMessages> = {
  en: {
    heading: "Portfolio projects",
    empty: "No published projects.",
    open: "Explore",
    back: "All projects",
    close: "Close details",
    detail: "Project details",
    loading: "Loading details…",
    error: "Details unavailable. Try again.",
    retry: "Try again",
    technologies: "Technologies",
    visit: "Visit project",
  },
  es: {
    heading: "Proyectos del portfolio",
    empty: "No hay proyectos publicados.",
    open: "Explorar",
    back: "Todos los proyectos",
    close: "Cerrar detalles",
    detail: "Detalles del proyecto",
    loading: "Cargando detalles…",
    error: "Detalles no disponibles. Inténtalo de nuevo.",
    retry: "Volver a intentarlo",
    technologies: "Tecnologías",
    visit: "Visitar el proyecto",
  },
};
