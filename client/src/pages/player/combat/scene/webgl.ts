/**
 * Whether the browser can draw with WebGL. The check makes a canvas that is thrown away, so PixiJS is not loaded for it.
 */
export function webglAvailable(): boolean {
  try {
    const canvas = document.createElement('canvas');

    return canvas.getContext('webgl2') !== null || canvas.getContext('webgl') !== null;
  } catch {
    return false;
  }
}

/**
 * Whether the screen is a phone: a touch screen, or a narrow window.
 *
 * @param maxWidth The width at and below which the window counts as narrow, in css pixels.
 */
export function isMobileScreen(maxWidth: number): boolean {
  return window.matchMedia(`(pointer: coarse), (max-width: ${maxWidth}px)`).matches;
}
