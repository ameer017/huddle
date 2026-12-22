import nextCoreWebVitals from "eslint-config-next/core-web-vitals";
import nextTypescript from "eslint-config-next/typescript";

const translateMessage = "User-facing text belongs in src/internationalization/messages; use t() from useInternationalization() or getInternationalization().";
const keyMessage = "Pass a translation key such as \"lobby.title\" (or t(...)), not text. Text belongs in src/internationalization/messages.";

// Attributes HTML reads out or shows.
const htmlTextAttributes = "aria-label|aria-description|aria-valuetext|alt|title|placeholder";
// Component props that carry words people read. A plain string here must be a translation key.
// (Not placeholder: on next/image it is a setting such as "blur".)
const componentTextProps = "title|description|label|eyebrow|heading|subtitle|caption|message|text|tooltip|alt|aria-label|aria-description";
// A translation key: dot-separated words, such as lobby.rooms.start.
const translationKey = "/^[a-z][A-Za-z0-9]*(\\.[A-Za-z0-9]+)+$/";
// Component props that hold code values, never words: class lists, URLs, SVG data, image sizes.
const componentCodeProps = "className|href|src|srcSet|sizes|d|viewBox|style|rel|target|placeholder";

const config = [
  ...nextCoreWebVitals,
  ...nextTypescript,
  {
    // Every word people read must come from the translation files, so all five languages stay complete.
    files: ["src/**/*.{ts,tsx}"],
    ignores: ["src/**/*.test.{ts,tsx}", "src/app/apple-icon.tsx"],
    rules: {
      // Text between tags. "huddle" is the wordmark: a brand name, the same in every language.
      "react/jsx-no-literals": ["error", { noStrings: false, allowedStrings: ["huddle"], ignoreProps: true }],
      "no-restricted-syntax": [
        "error",
        // Text in HTML attributes, as a string or a template: <button aria-label="Close">.
        {
          selector: `JSXOpeningElement[name.name=/^([a-z]|Link$)/] > JSXAttribute[name.name=/^(${htmlTextAttributes})$/] > Literal[value=/\\p{L}/u]`,
          message: translateMessage,
        },
        {
          selector: `JSXOpeningElement[name.name=/^([a-z]|Link$)/] > JSXAttribute[name.name=/^(${htmlTextAttributes})$/] > JSXExpressionContainer > TemplateLiteral`,
          message: translateMessage,
        },
        {
          selector: "JSXOpeningElement[name.name='Image'] > JSXAttribute[name.name='alt'] > Literal[value=/\\p{L}/u]",
          message: translateMessage,
        },
        // Text props on components: <EmptyState title="Nobody is here yet" />. Keys such as "lobby.title" pass.
        {
          selector: `JSXOpeningElement[name.name=/^[A-Z]/] > JSXAttribute[name.name=/^(${componentTextProps})$/] > Literal[value=/\\p{L}/u]:not([value=${translationKey}])`,
          message: keyMessage,
        },
        {
          selector: `JSXOpeningElement[name.name=/^[A-Z]/] > JSXAttribute[name.name=/^(${componentTextProps})$/] > JSXExpressionContainer > TemplateLiteral`,
          message: keyMessage,
        },
        // Any other component prop holding words with spaces: <Card note="Opens soon" />. Values like variant="primary" pass.
        {
          selector: `JSXOpeningElement[name.name=/^[A-Z]/] > JSXAttribute:not([name.name=/^(${componentCodeProps}|${componentTextProps})$/]) > Literal[value=/\\p{L}[^\\n]*\\s\\S|\\s\\p{L}/u]`,
          message: translateMessage,
        },
      ],
    },
  },
  {
    ignores: [".next/**", "node_modules/**", "coverage/**", "next-env.d.ts"],
  },
];

export default config;
