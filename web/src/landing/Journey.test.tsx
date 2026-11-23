import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Journey } from "./Journey";

describe("Journey", () => {
  it("advances on its own and stops when paused", () => {
    vi.useFakeTimers();
    try {
      render(<Journey />);
      const caption = () => screen.getByText(/^\d\./).textContent;
      expect(caption()).toMatch(/^1\. A Stripe/);

      act(() => vi.advanceTimersByTime(3200));
      expect(caption()).toMatch(/^2\. Headers/);

      act(() => screen.getByRole("button", { name: "Pausar a animação" }).click());
      act(() => vi.advanceTimersByTime(10_000));
      expect(caption()).toMatch(/^2\./);
      expect(screen.getByRole("button", { name: "Tocar a animação" })).toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });

  it("jumps to a step when its chip is clicked", async () => {
    render(<Journey />);
    await userEvent.click(screen.getByRole("button", { name: /Reenviar/ }));

    expect(screen.getByRole("button", { name: /Reenviar/ })).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByText(/^4\. Um clique reenvia/)).toBeInTheDocument();
    expect(screen.getByText("localhost:3000/webhooks")).toBeInTheDocument();
  });
});
