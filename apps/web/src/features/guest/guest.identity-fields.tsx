"use client";

import { useCallback, useId, useRef, useState, type KeyboardEvent } from "react";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { GuestAvatar } from "./guest.avatar";
import { avatarLabel, avatarSetOf, avatarSets, type AvatarId, type AvatarSetId } from "./guest.avatars";
import { isValidNickname, NICKNAME_MAX, nicknameLength } from "./guest.nickname";

type NicknameFieldProps = {
  value: string;
  onChange: (value: string) => void;
  onRandom: () => void;
  /** Show the length error only after the guest has tried to continue, not while they type. */
  showError: boolean;
};

export function NicknameField({ value, onChange, onRandom, showError }: NicknameFieldProps) {
  const { t } = useInternationalization();
  const id = useId();
  const invalid = showError && !isValidNickname(value);
  return (
    <div className="flex flex-col gap-2">
      <label htmlFor={id} className="text-sm font-bold text-fg">
        {t("guest.fields.nickname")}
      </label>
      <div className="flex gap-2">
        <input
          id={id}
          type="text"
          value={value}
          onChange={(event) => onChange(event.target.value)}
          maxLength={NICKNAME_MAX}
          autoComplete="off"
          autoCapitalize="words"
          spellCheck={false}
          aria-invalid={invalid}
          aria-describedby={`${id}-help`}
          className={cx(
            "h-13 min-w-0 flex-1 rounded-2xl border-[1.5px] bg-surface px-4 text-[17px] font-bold text-fg outline-none transition-colors focus:border-accent",
            invalid ? "border-danger" : "border-line",
          )}
        />
        <button
          type="button"
          onClick={onRandom}
          aria-label={t("guest.fields.randomNickname")}
          className="grid size-13 shrink-0 place-items-center rounded-2xl border border-line bg-elevated text-fg transition-colors hover:border-line-strong"
        >
          <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
            <path d="M7 3h10a4 4 0 0 1 4 4v10a4 4 0 0 1-4 4H7a4 4 0 0 1-4-4V7a4 4 0 0 1 4-4z" />
            <path d="M8.5 8.5h.01M15.5 8.5h.01M12 12h.01M8.5 15.5h.01M15.5 15.5h.01" strokeWidth="2.6" />
          </svg>
        </button>
      </div>
      <div id={`${id}-help`} className="flex justify-between gap-3 text-[13px] font-semibold">
        <span className={invalid ? "text-danger-fg" : "text-muted"}>{invalid ? t("guest.fields.nicknameError") : t("guest.fields.nicknameHelp")}</span>
        <span className="text-muted" aria-hidden="true">
          {t("guest.fields.count", { count: nicknameLength(value), max: NICKNAME_MAX })}
        </span>
      </div>
    </div>
  );
}

type AvatarPickerProps = {
  value: AvatarId;
  onChange: (id: AvatarId) => void;
  /** grid: 6 columns, for the first pick. row: one scrolling line, for Profile. */
  layout: "grid" | "row";
  labelledBy: string;
};

/**
 * The avatar sets as tabs, and the open set as a radio group. Arrow keys move the choice within a set,
 * like native radio buttons. The set holding the current avatar opens first.
 */
export function AvatarPicker({ value, onChange, layout, labelledBy }: AvatarPickerProps) {
  const { t } = useInternationalization();
  const group = useRef<HTMLDivElement>(null);
  const [openSet, setOpenSet] = useState<AvatarSetId>(() => avatarSetOf(value));
  // A shuffle can land in another set; follow it there.
  const [followed, setFollowed] = useState(value);
  if (followed !== value) {
    setFollowed(value);
    setOpenSet(avatarSetOf(value));
  }
  const ids = (avatarSets.find((set) => set.id === openSet) ?? avatarSets[0]).ids as readonly AvatarId[];
  const focusIndex = Math.max(0, ids.indexOf(value));

  const onKeyDown = useCallback(
    (event: KeyboardEvent<HTMLDivElement>) => {
      const step = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[event.key];
      if (!step) return;
      event.preventDefault();
      const rtl = getComputedStyle(event.currentTarget).direction === "rtl";
      const horizontal = event.key === "ArrowLeft" || event.key === "ArrowRight";
      const delta = rtl && horizontal ? -step : step;
      const current = ids.indexOf(value);
      const next = ids[((current < 0 ? 0 : current) + delta + ids.length) % ids.length] as AvatarId;
      onChange(next);
      group.current?.querySelector<HTMLElement>(`[data-avatar="${next}"]`)?.focus();
    },
    [ids, value, onChange],
  );

  const size = layout === "grid" ? 46 : 48;
  return (
    <div className="flex flex-col gap-3">
      <div role="tablist" aria-label={t("guest.fields.avatarSets")} className="flex gap-1.5">
        {avatarSets.map((set) => {
          const on = set.id === openSet;
          return (
            <button
              key={set.id}
              type="button"
              role="tab"
              aria-selected={on}
              onClick={() => setOpenSet(set.id)}
              className={cx(
                "h-9 rounded-full px-3.5 text-[13px] font-bold transition-colors",
                on ? "bg-accent-soft text-accent" : "text-muted hover:bg-elevated hover:text-fg",
              )}
            >
              {t(set.label)}
            </button>
          );
        })}
      </div>
      <div
        ref={group}
        role="radiogroup"
        aria-labelledby={labelledBy}
        onKeyDown={onKeyDown}
        className={cx(
          layout === "grid" ? "grid grid-cols-6 gap-x-2 gap-y-3.5 pt-1.5" : "scrollbar-none -mx-5 flex gap-2.5 overflow-x-auto px-5 py-1.5 md:-mx-1 md:flex-wrap md:px-1",
        )}
      >
        {ids.map((id, index) => {
          const on = id === value;
          return (
            <button
              key={id}
              type="button"
              role="radio"
              aria-checked={on}
              aria-label={avatarLabel(id, t)}
              tabIndex={index === focusIndex ? 0 : -1}
              data-avatar={id}
              onClick={() => onChange(id)}
              className={cx(
                "relative grid shrink-0 place-items-center justify-self-center rounded-full transition-shadow",
                on ? "shadow-[0_0_0_3px_var(--color-bg),0_0_0_5.5px_var(--color-accent-fill)]" : "hover:shadow-[0_0_0_3px_var(--color-bg),0_0_0_5px_var(--color-line-strong)]",
              )}
              style={{ width: size + 2, height: size + 2 }}
            >
              <GuestAvatar avatarId={id} size={size} decorative />
              {on ? (
                <span aria-hidden="true" className="absolute -bottom-0.5 -end-0.5 grid size-[18px] place-items-center rounded-full border-2 border-bg bg-accent-fill text-on-accent">
                  <Icon name="check" size={11} strokeWidth={3.2} />
                </span>
              ) : null}
            </button>
          );
        })}
      </div>
    </div>
  );
}
