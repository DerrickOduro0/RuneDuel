// Class mastery: one 1-10 track per class, shown on the profile panel and the Character screen.

// One row per class. The player's own class fills up; the others stay locked, because class is chosen once.
export function MasteryList({ mastery, compact = false }) {
  if (!mastery?.tracks) return null;
  return <div className={`mastery-list ${compact ? "is-compact" : ""}`}>
    {mastery.tracks.map((t) => {
      const next = t.rewards?.find((r) => r.level === t.level + 1);
      return <div className={`attr-row mastery-row ${t.locked ? "is-locked" : ""}`} key={t.className}>
        <span className="attr-icon mastery-level" aria-label={`Mastery level ${t.level}`}>{t.locked ? "🔒" : t.level}</span>
        <div className="attr-body">
          <div className="attr-head"><b>{t.className}</b><span>{t.locked ? "Locked" : t.maxLevel ? "Max mastery" : `${t.xp} / ${t.xpToNext} XP`}</span></div>
          <div className="attr-bar">{Array.from({ length: mastery.maxLevel }).map((_, index) => <i key={index} className={!t.locked && index < t.level ? "on" : ""} />)}</div>
          <small>
            {t.locked ? "Only your chosen class earns mastery."
              : <>{t.title ? <b>{t.title}</b> : "No title yet"}
                  {next && ` · Next: ${next.coins} coins${next.title ? `, title “${next.title}”` : ""}${next.frameKey ? ", mastery frame" : ""}`}
                  {t.frameKey && ` · Frame unlocked`}</>}
          </small>
        </div>
      </div>;
    })}
  </div>;
}

// The notice under a finished duel when it raised the class's mastery level.
export function MasteryLevelUp({ levelUp }) {
  if (!levelUp) return null;
  return <p className="result-levelup result-mastery">
    <b>{levelUp.className} mastery {levelUp.level}!</b> +{levelUp.coins} coins
    {levelUp.title ? ` · Title: ${levelUp.title}` : ""}{levelUp.frameKey ? " · Mastery frame unlocked" : ""}
  </p>;
}
