import nextCoreWebVitals from "eslint-config-next/core-web-vitals";
import nextTypescript from "eslint-config-next/typescript";

const translateMessage = "User-facing text belongs in src/internationalization/messages; use t() from useInternationalization() or getInternationalization().";

const config = [
  ...nextCoreWebVitals,
  ...nextTypescript,
  {
    // Every word people read must come from the translation files, so all five languages stay complete.
    files: ["src/**/*.tsx"],
    ignores: ["src/**/*.test.tsx", "src/app/apple-icon.tsx"],
    rules: {
      // "huddle" is the wordmark: a brand name, the same in every language.
      "react/jsx-no-literals": ["error", { noStrings: false, allowedStrings: ["huddle"], ignoreProps: true }],
      "no-restricted-syntax": [
        "error",
        {
          selector: "JSXOpeningElement[name.name=/^([a-z]|Link$)/] > JSXAttribute[name.name=/^(aria-label|aria-description|aria-valuetext|alt|title|placeholder)$/] > Literal[value=/\\p{L}/u]",
          message: translateMessage,
        },
        {
          selector: "JSXOpeningElement[name.name=/^([a-z]|Link$)/] > JSXAttribute[name.name=/^(aria-label|aria-description|aria-valuetext|alt|title|placeholder)$/] > JSXExpressionContainer > TemplateLiteral",
          message: translateMessage,
        },
        {
          selector: "JSXOpeningElement[name.name='Image'] > JSXAttribute[name.name='alt'] > Literal[value=/\\p{L}/u]",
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
