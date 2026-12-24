import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { createElement } from "react";
import { afterEach, vi } from "vitest";

afterEach(() => {
  cleanup();
});

// next/image needs Next's image loader; tests only care that an <img> is rendered.
vi.mock("next/image", () => ({
  default: ({ src, alt, ...rest }: { src: string | { src: string }; alt: string } & Record<string, unknown>) => {
    const imgProps = { ...rest };
    for (const nextOnly of ["priority", "placeholder", "blurDataURL", "fill", "sizes"]) delete imgProps[nextOnly];
    return createElement("img", { src: typeof src === "string" ? src : src.src, alt, ...imgProps });
  },
}));

// jsdom has no layout, so it leaves out scrolling. The room feed scrolls to its newest line.
if (!Element.prototype.scrollIntoView) Element.prototype.scrollIntoView = () => undefined;
