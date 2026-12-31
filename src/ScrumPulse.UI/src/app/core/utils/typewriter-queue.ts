export type TypewriterEmitter = (text: string) => void;

export interface TypewriterOptions {
  readonly tickMs?: number;

  /** Types faster when there is more to type, so it never takes longer than this. */
  readonly maximumDrainMs?: number;
}

/** Types text a few characters at a time. Has no Angular in it, so tests can use fake timers. */
export class TypewriterQueue {
  private readonly tickMs: number;
  private readonly maximumDrainMs: number;

  private pending = '';
  private timerHandle: ReturnType<typeof setInterval> | null = null;
  private remainingTicks = 0;

  constructor(
    private readonly emit: TypewriterEmitter,
    options: TypewriterOptions = {}
  ) {
    this.tickMs = options.tickMs ?? 40;
    this.maximumDrainMs = options.maximumDrainMs ?? 2_000;
  }

  get isRevealing(): boolean {
    return this.timerHandle !== null;
  }

  get pendingLength(): number {
    return this.pending.length;
  }

  enqueue(text: string): void {
    if (!text) {
      return;
    }

    this.pending += text;
    const fullTicks = Math.max(1, Math.floor(this.maximumDrainMs / this.tickMs));
    this.remainingTicks = Math.max(this.remainingTicks, fullTicks);
    this.startRevealing();
  }

  flush(): void {
    this.stopRevealing();

    if (this.pending) {
      const remaining = this.pending;
      this.pending = '';
      this.emit(remaining);
    }
  }

  dispose(): void {
    this.stopRevealing();
    this.pending = '';
  }

  private startRevealing(): void {
    if (this.timerHandle !== null) {
      return;
    }

    this.timerHandle = setInterval(() => this.releaseNextSlice(), this.tickMs);
  }

  private releaseNextSlice(): void {
    const slice = this.pending.slice(0, this.charactersPerTick());
    this.pending = this.pending.slice(slice.length);
    this.remainingTicks = Math.max(1, this.remainingTicks - 1);
    this.emit(slice);

    if (!this.pending) {
      this.stopRevealing();
    }
  }

  private charactersPerTick(): number {
    const ticksAvailable = Math.max(1, this.remainingTicks);

    return Math.max(1, Math.ceil(this.pending.length / ticksAvailable));
  }

  private stopRevealing(): void {
    this.remainingTicks = 0;
    if (this.timerHandle !== null) {
      clearInterval(this.timerHandle);
      this.timerHandle = null;
    }
  }
}
