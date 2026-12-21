/**
 * Lobby panels: on phones the heading sits above a card; from md up the whole section is the card.
 * One markup tree, restyled at the breakpoint.
 */
export const lobbyPanel =
  "flex flex-col gap-3 md:h-full md:gap-4 md:rounded-[var(--radius-card)] md:border md:border-line md:bg-surface md:p-[22px]";

export const lobbyPanelBody =
  "flex flex-col gap-3.5 rounded-[var(--radius-card)] border border-line bg-surface p-[18px] md:gap-4 md:rounded-none md:border-0 md:bg-transparent md:p-0";
