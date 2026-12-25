import type { Metadata } from "next";
import { EntryScreen } from "@/features/guest/guest.entry";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots, publicRobots, shareMetadata } from "@/lib/lib.seo";

export async function generateMetadata({
  searchParams,
}: {
  searchParams: Promise<{ invite?: string | string[] }>;
}): Promise<Metadata> {
  const { t, locale } = await getInternationalization();
  const title = t("meta.title");
  const description = t("meta.description");
  const invite = (await searchParams).invite;
  // An invite token can ride on the entry URL during onboarding. Keep that address out of the index.
  const carryingInvite = typeof invite === "string" ? invite.trim() !== "" : Array.isArray(invite) && invite.some((value) => value.trim() !== "");
  return {
    title: { absolute: title },
    description,
    alternates: { canonical: "/" },
    robots: carryingInvite ? privateRobots : publicRobots,
    ...shareMetadata(title, description, { locale, url: "/" }),
  };
}

/** The front door. A returning guest is sent straight on to the lobby. */
export default function Home() {
  return <EntryScreen />;
}
