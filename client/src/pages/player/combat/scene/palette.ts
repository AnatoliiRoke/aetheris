/**
 * The colours of the scene. The canvas cannot read the custom properties of the page, so they are read once from the
 * tokens (`client/src/styles/tokens.css`) and turned into the numbers the canvas takes; the scene has no colour of its own.
 */
export interface Colour {
  /** The colour as a number, `0xRRGGBB`. */
  color: number;
  /** The opacity from zero to one. */
  alpha: number;
}

/**
 * The tokens the scene draws with.
 */
export interface Palette {
  background: Colour;
  planet: Colour;
  border: Colour;
  borderStrong: Colour;
  own: Colour;
  ownBright: Colour;
  enemy: Colour;
  ally: Colour;
  neutral: Colour;
  shield: Colour;
  armor: Colour;
  hullGood: Colour;
  hullWarn: Colour;
  hullBad: Colour;
  text: Colour;
  textSoft: Colour;
  fog: Colour;
}

const tokenNames: Record<keyof Palette, string> = {
  background: '--bg-0',
  planet: '--bg-3',
  border: '--border',
  borderStrong: '--border-strong',
  own: '--accent',
  ownBright: '--accent-hover',
  enemy: '--danger',
  ally: '--success',
  neutral: '--warning',
  shield: '--research',
  armor: '--group-metal',
  hullGood: '--success',
  hullWarn: '--warning',
  hullBad: '--danger',
  text: '--text-1',
  textSoft: '--text-soft',
  fog: '--bg-0',
};

const hexShort = 3;
const hexLong = 6;
const hexRadix = 16;
const channelMax = 255;

/**
 * Turns the value of a colour token (`#RRGGBB`, `#RGB` or `rgba(r, g, b, a)`) into a number and an opacity.
 * A value that is not a colour gives opaque white, so a missing token is seen on the screen and does not stop the drawing.
 *
 * @param value The value of the token.
 */
export function parseColour(value: string): Colour {
  const text = value.trim();

  if (text.startsWith('#')) {
    const digits = text.slice(1);
    const full = digits.length === hexShort ? [...digits].map((digit) => digit + digit).join('') : digits;

    if (full.length === hexLong && /^[0-9a-fA-F]+$/.test(full)) {
      return { color: Number.parseInt(full, hexRadix), alpha: 1 };
    }
  }

  const match = /^rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)\s*(?:,\s*([\d.]+)\s*)?\)$/.exec(text);

  if (match !== null) {
    const [red, green, blue] = [match[1], match[2], match[3]].map((channel) => Math.min(Math.max(Math.round(Number(channel)), 0), channelMax));

    return { color: (red << 16) | (green << 8) | blue, alpha: match[4] === undefined ? 1 : Number(match[4]) };
  }

  return { color: 0xffffff, alpha: 1 };
}

/**
 * Reads the palette of the scene from the tokens of the page.
 *
 * @param root The element the tokens are read from; the whole page when none is given.
 */
export function readPalette(root: Element = document.documentElement): Palette {
  const style = getComputedStyle(root);
  const entries = (Object.keys(tokenNames) as (keyof Palette)[]).map((name) => [name, parseColour(style.getPropertyValue(tokenNames[name]))] as const);

  return Object.fromEntries(entries) as unknown as Palette;
}

/**
 * Reads the font of the page from its token, for the letters written on the canvas.
 *
 * @param root The element the token is read from; the whole page when none is given.
 */
export function readFont(root: Element = document.documentElement): string {
  return getComputedStyle(root).getPropertyValue('--font').trim() || 'sans-serif';
}
