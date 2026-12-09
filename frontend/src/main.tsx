import React from "react";
import ReactDOM from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { createTheme, CssBaseline, ThemeProvider } from "@mui/material";
import App from "./app/App";
import "./styles/global.css";
import "./styles/school.css";
const query = new QueryClient();
const theme = createTheme({
  palette: {
    primary: { main: "#1853a7" },
    secondary: { main: "#527bb0" },
    background: { default: "#f8faff", paper: "#ffffff" },
    text: { primary: "#132943", secondary: "#465973" },
  },
  typography: {
    fontFamily: '"Inter", "Segoe UI", system-ui, sans-serif',
    button: { textTransform: "none", fontWeight: 600, fontSize: "0.9rem" },
    h4: {
      fontSize: "2.4rem",
      fontWeight: 650,
      letterSpacing: "-0.055em",
      lineHeight: 1.15,
    },
  },
  shape: { borderRadius: 6 },
  components: {
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: {
        root: {
          padding: "13px 23px",
          borderRadius: 5,
          transition: "background .2s, transform .2s",
          "&:hover": { boxShadow: "0 3px 12px #173c6b15" },
        },
        outlined: { borderColor: "#aebfd6" },
      },
    },
    MuiOutlinedInput: {
      styleOverrides: {
        root: {
          borderRadius: 6,
          background: "#ffffff",
          "& fieldset": { borderColor: "#c5d2e3" },
          "&.Mui-focused fieldset": { borderWidth: 1 },
        },
      },
    },
    MuiAlert: { styleOverrides: { root: { borderRadius: 6 } } },
    MuiLink: {
      defaultProps: { underline: "hover" },
      styleOverrides: { root: { fontWeight: 600 } },
    },
  },
});
ReactDOM.createRoot(document.getElementById("root")!).render(
  <React.StrictMode>
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <QueryClientProvider client={query}>
        <BrowserRouter>
          <App />
        </BrowserRouter>
      </QueryClientProvider>
    </ThemeProvider>
  </React.StrictMode>,
);
