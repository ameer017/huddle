import type { QueryClient } from "@tanstack/react-query";
import { render, renderHook, type RenderOptions } from "@testing-library/react";
import type { ReactElement, ReactNode } from "react";
import type { Locale } from "@/internationalization/internationalization.config";
import { allMessages } from "@/internationalization/internationalization.messages";
import { InternationalizationProvider } from "@/internationalization/internationalization.provider";
import { createTestQueryClient, queryWrapper } from "./query.client";

type ProviderOptions = {
  /** Language to render in. Defaults to English. */
  locale?: Locale;
  /** Pass one in to read or seed the cache from the test. Defaults to a fresh, empty one. */
  queryClient?: QueryClient;
};

/** Wraps children in the same providers the app's root layout uses: query cache, then language. */
function providers({ locale = "en", queryClient = createTestQueryClient() }: ProviderOptions) {
  const Query = queryWrapper(queryClient);
  return function Providers({ children }: { children: ReactNode }) {
    return (
      <Query>
        <InternationalizationProvider locale={locale} messages={allMessages[locale]}>
          {children}
        </InternationalizationProvider>
      </Query>
    );
  };
}

/** `renderWithProviders(<HealthPanel … />, { locale: "fr" })` */
export function renderWithProviders(ui: ReactElement, { locale, queryClient, ...options }: ProviderOptions & Omit<RenderOptions, "wrapper"> = {}) {
  return render(ui, { wrapper: providers({ locale, queryClient }), ...options });
}

/** `renderHookWithProviders(() => useApiHealth(url), { queryClient })` */
export function renderHookWithProviders<Result>(hook: () => Result, options: ProviderOptions = {}) {
  return renderHook(hook, { wrapper: providers(options) });
}
