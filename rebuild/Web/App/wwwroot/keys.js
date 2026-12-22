// What each key is to the page: the walk letters, the arrows that pan the map while held, the save chord, and the keys a
// field or a list keeps for itself.

const WALK = { w: 'north', a: 'west', s: 'south', d: 'east' };
/** The way a letter walks, or undefined. */
export const walkDir = (key) => WALK[key.toLowerCase()];

const ARROWS = { ArrowUp: [0, -1], ArrowRight: [1, 0], ArrowDown: [0, 1], ArrowLeft: [-1, 0] };
export const isArrow = (key) => Object.hasOwn(ARROWS, key);

/** Ctrl+S or Cmd+S. Shift makes it the browser's own, and Ctrl+Alt is how some keyboards type a letter. */
export const isSaveKey = (e) => (e.ctrlKey || e.metaKey) && !e.altKey && !e.shiftKey && e.key.toLowerCase() === 's';

/** The arrows down now, and the way they point together: a unit vector, or null when none is held or they cancel. */
export function heldArrows() {
  const held = new Set();
  return {
    press: (key) => held.add(key),
    release: (key) => held.delete(key),
    clear: () => held.clear(),
    dir: () => {
      const x = [...held].reduce((sum, key) => sum + ARROWS[key][0], 0),
        y = [...held].reduce((sum, key) => sum + ARROWS[key][1], 0),
        length = Math.hypot(x, y);
      return length ? { x: x / length, y: y / length } : null;
    },
  };
}

const FIELDS = 'input, select, textarea, [contenteditable]';
const scrolls = (el) => {
  const { overflowX, overflowY } = el.ownerDocument.defaultView.getComputedStyle(el),
    can = (overflow) => overflow === 'auto' || overflow === 'scroll';
  return (el.scrollHeight > el.clientHeight && can(overflowY)) || (el.scrollWidth > el.clientWidth && can(overflowX));
};
/** Whether a key pressed with `target` focused is that element's own: every key of a field, and an arrow that scrolls it. */
export const keepsKeys = (target, key) =>
  !!target.matches && (target.matches(FIELDS) || (isArrow(key) && scrolls(target)));
