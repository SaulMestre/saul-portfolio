import { createRoot } from "react-dom/client";
import { PortfolioApp } from "../src/mcp/portfolio-app";
import "../src/app/globals.css";

createRoot(document.getElementById("root")!).render(<PortfolioApp />);
