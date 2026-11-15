import { combatConfig } from '../../../../config/combat';

const msPerSecond = 1000;

/**
 * What the meter has seen over its last frames.
 */
export interface FpsSummary {
  /** The frames counted. */
  frames: number;
  /** The mean number of frames per second. */
  average: number;
  /** The rate of the slowest frame. */
  minimum: number;
  /** The mean time of drawing a frame, in milliseconds. */
  frameMs: number;
}

/**
 * Counts the frame rate of the scene for the developer (`?perf=1`, task 00069). The scene is drawn only when something
 * changes, so the rate means something while the camera moves: the meter reads the gap between the frames and the time the
 * drawing of a frame took.
 */
export class FpsMeter {
  private readonly gaps: number[] = [];
  private readonly costs: number[] = [];
  private last: number | null = null;

  /**
   * Notes a frame.
   *
   * @param now The time the frame started, in milliseconds.
   * @param costMs How long the drawing of the frame took, in milliseconds.
   */
  record(now: number, costMs: number): void {
    if (this.last !== null) {
      this.gaps.push(now - this.last);

      if (this.gaps.length > combatConfig.fpsWindow) {
        this.gaps.shift();
      }
    }

    this.last = now;
    this.costs.push(costMs);

    if (this.costs.length > combatConfig.fpsWindow) {
      this.costs.shift();
    }
  }

  /**
   * Forgets the frames, for the start of a new run of the camera.
   */
  reset(): void {
    this.gaps.length = 0;
    this.costs.length = 0;
    this.last = null;
  }

  /**
   * The summary of the frames kept.
   */
  summary(): FpsSummary {
    const meanGap = this.gaps.length === 0 ? 0 : this.gaps.reduce((total, gap) => total + gap, 0) / this.gaps.length;
    const worstGap = this.gaps.length === 0 ? 0 : Math.max(...this.gaps);
    const meanCost = this.costs.length === 0 ? 0 : this.costs.reduce((total, cost) => total + cost, 0) / this.costs.length;

    return {
      frames: this.costs.length,
      average: meanGap > 0 ? msPerSecond / meanGap : 0,
      minimum: worstGap > 0 ? msPerSecond / worstGap : 0,
      frameMs: meanCost,
    };
  }
}
