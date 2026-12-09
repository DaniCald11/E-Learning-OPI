import { useEffect, useRef, useState } from "react";
import { Alert } from "@mui/material";

type FeedbackProps = { message: string; severity?: "success" | "error" };

export function SaveFeedback(props: FeedbackProps) {
  return <FeedbackAlert key={props.severity + props.message} {...props} />;
}

function FeedbackAlert({ message, severity = "success" }: FeedbackProps) {
  const [dismissed, setDismissed] = useState(false);
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    ref.current?.focus({ preventScroll: true });
    ref.current?.scrollIntoView({
      block: "start",
      behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches
        ? "instant"
        : "smooth",
    });
    if (severity === "success") {
      const timer = window.setTimeout(() => setDismissed(true), 2500);
      return () => window.clearTimeout(timer);
    }
  }, [message, severity]);
  if (dismissed && severity === "success") return null;
  return (
    <Alert
      ref={ref}
      tabIndex={-1}
      severity={severity}
      sx={{ scrollMarginTop: 24 }}
    >
      {message}
    </Alert>
  );
}
