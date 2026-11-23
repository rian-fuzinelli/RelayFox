/** RelayFox's mascot: a fox with a little antenna, drawn for this project. Decorative. */
export function Fox({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 160 150" className={className} aria-hidden="true" focusable="false">
      {/* antenna */}
      <path d="M98 22 Q104 8 116 6" fill="none" stroke="#ece7da" strokeWidth="3" strokeLinecap="round" />
      <circle cx="117" cy="6" r="5" fill="#6fcf97" />
      {/* ears */}
      <path d="M30 70 L44 18 L72 52 Z" fill="#e2762c" />
      <path d="M130 70 L116 18 L88 52 Z" fill="#e2762c" />
      <path d="M40 60 L46 32 L62 52 Z" fill="#3a2a22" />
      <path d="M120 60 L114 32 L98 52 Z" fill="#3a2a22" />
      {/* head */}
      <path d="M24 70 Q28 40 80 42 Q132 40 136 70 Q138 104 80 132 Q22 104 24 70 Z" fill="#f08a3c" />
      {/* cheeks */}
      <path d="M30 80 Q48 104 80 132 Q60 118 46 112 Q32 100 30 80 Z" fill="#fbf3e6" />
      <path d="M130 80 Q112 104 80 132 Q100 118 114 112 Q128 100 130 80 Z" fill="#fbf3e6" />
      <path d="M56 96 Q80 108 104 96 Q96 124 80 132 Q64 124 56 96 Z" fill="#fbf3e6" />
      {/* eyes */}
      <ellipse cx="60" cy="78" rx="6" ry="7.5" fill="#1d1a19" />
      <ellipse cx="100" cy="78" rx="6" ry="7.5" fill="#1d1a19" />
      <circle cx="62" cy="75" r="2" fill="#fff" />
      <circle cx="102" cy="75" r="2" fill="#fff" />
      {/* nose and smile */}
      <ellipse cx="80" cy="104" rx="7" ry="5" fill="#1d1a19" />
      <path d="M72 114 Q80 120 88 114" fill="none" stroke="#1d1a19" strokeWidth="2.5" strokeLinecap="round" />
    </svg>
  );
}
