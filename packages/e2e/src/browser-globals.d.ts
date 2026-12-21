/**
 * What Cueline's browser scripts (src/core/Cueline/Browser) put on the page's window, as the runners
 * call it from Playwright's `evaluate` and Cypress's `cy.window()`.
 */
interface Window {
  __cuelineLook?: {
    scrollTo(el: Element, durationMs: number, mode: 'when-needed' | 'center'): Promise<void>;
    light(el: Element, style: string, outline: unknown): void;
    release(): void;
  };
  __cuelineCursor?: {
    moveTo(x: number, y: number, durationMs: number): Promise<void>;
    press(): void;
    release(): void;
  };
  __cuelineSlate?: {
    show(colour: string): void;
    hide(): void;
    painted(): Promise<unknown>;
  };
  __cuelineRedact?: {
    tag(elements: Element[]): number;
    update(): unknown;
  };
}
