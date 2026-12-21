import { redirect } from "next/navigation";

/** Guest entry lands here in Phase 2. Until then, Discover is the front door. */
export default function Home() {
  redirect("/lobby");
}
