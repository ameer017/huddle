import { ImageResponse } from "next/og";

// Home-screen icon. iOS fills transparent pixels with black, so the mark sits on warm cream.
export const size = { width: 180, height: 180 };
export const contentType = "image/png";

export default function AppleIcon() {
  return new ImageResponse(
    (
      <div style={{ width: "100%", height: "100%", display: "flex", alignItems: "center", justifyContent: "center", background: "#f3f0e9" }}>
        <svg width="112" height="126" viewBox="16 2 148 166">
          <circle cx="50" cy="27" r="21" fill="#273747" />
          <circle cx="130" cy="27" r="21" fill="#66809a" />
          <path
            d="M20,148V91Q20,59 50,59Q68,59 82,77L90,87L98,77Q112,59 130,59Q160,59 160,91V148Q160,164 144,164H130Q114,164 114,148V119L99,134Q90,143 81,134L66,119V148Q66,164 50,164H36Q20,164 20,148Z"
            fill="#273747"
          />
        </svg>
      </div>
    ),
    size,
  );
}
