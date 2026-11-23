import { useEffect, type RefObject } from "react";

/** Fades sections in as they scroll into view. Without IntersectionObserver, everything stays visible. */
export function useReveal(root: RefObject<HTMLElement | null>, selector = ".rf-section") {
  useEffect(() => {
    const container = root.current;
    if (!container || typeof IntersectionObserver === "undefined") {
      return;
    }

    const targets = Array.from(container.querySelectorAll<HTMLElement>(selector));
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            entry.target.classList.add("rf-reveal-in");
            observer.unobserve(entry.target);
          }
        }
      },
      { rootMargin: "0px 0px -10% 0px", threshold: 0.08 },
    );

    for (const target of targets) {
      target.classList.add("rf-reveal");
      observer.observe(target);
    }

    return () => observer.disconnect();
  }, [root, selector]);
}
