/// <reference types="cypress" />
import type { ProjectSettings } from '../core/project';
import type { Box } from '../core/step';
import type { Tempo } from '../core/timeline';

/** An element on camera: a selector, or a function that finds it with `cy`. */
export type Target = string | (() => Cypress.Chainable<JQuery<any>>);

/**
 * Puts an element on camera. Every method queues commands: it brings the element into view, travels
 * the cursor a viewer sees there, lights it and writes down its box. A plain run only acts.
 */
export interface CypressCamera {
  pointAt(target: Target): void;
  click(target: Target): void;
  type(target: Target, text: string): void;
  select(target: Target, value: string | string[]): void;
}

/** What the camera needs to know about the run it films. */
export interface CypressScene {
  readonly audience: boolean;
  readonly tempo: Tempo;
  readonly settings: ProjectSettings;
  /** The boxes the current step touched. */
  readonly marks: Box[];
  /** The wait the step being played owes its sentence, queued before its first click (look.timing: auto). */
  pointerCueMs: number;
}

/** The camera of a run. */
export function cypressCamera(scene: CypressScene): CypressCamera {
  const find = (target: Target) => (typeof target === 'string' ? cy.get(target) : target());

  const frame = (target: Target) => {
    find(target).should('be.visible');

    if (scene.audience) {
      find(target).then($el => {
        const el = $el[0];
        return el.ownerDocument.defaultView?.__cuelineLook?.scrollTo(el, scene.tempo.scrollMs, scene.settings.scroll);
      });
    }

    return find(target).then($el => {
      const el = $el[0];
      const box = el.getBoundingClientRect();
      const x = box.left + box.width / 2;
      const y = box.top + box.height / 2;

      scene.marks.push({ x: Math.round(box.left), y: Math.round(box.top), w: Math.round(box.width), h: Math.round(box.height) });

      if (!scene.audience) return;

      const win = el.ownerDocument.defaultView;
      win?.__cuelineLook?.light(el, scene.settings.highlight, scene.settings.outline);
      return win?.__cuelineCursor?.moveTo(x, y, scene.tempo.cursorTravelMs);
    });
  };

  // On camera the page has already travelled to the element (look.js), and the cursor stands on the
  // box written down. Cypress's own scroll — the element to the top, before every action — would
  // move the page from under both.
  const still = () => (scene.audience ? { scrollBehavior: false as const } : {});

  const cursor = (down: boolean) => {
    if (!scene.audience) return;
    cy.window({ log: false }).then(win => (down ? win.__cuelineCursor?.press() : win.__cuelineCursor?.release()));
  };

  const click = (target: Target) => {
    // Queued where the step reaches for the pointer, so what it showed before is on screen as the
    // sentence starts (look.timing: auto). Spent once per step.
    if (scene.pointerCueMs > 0) {
      cy.wait(scene.pointerCueMs, { log: false });
      scene.pointerCueMs = 0;
    }
    frame(target);
    cursor(true);
    find(target).click(still());
    cursor(false);
  };

  return {
    pointAt: target => {
      frame(target);
    },
    click,
    type: (target, text) => {
      click(target);
      find(target).clear(still()).type(text, { delay: scene.tempo.typingDelayMs, ...still() });
    },
    select: (target, value) => {
      frame(target);
      find(target).select(value);
    },
  };
}

/** The camera of a story being read: every use refuses, because nothing is played yet. */
export function refusingCamera(): CypressCamera {
  const refuse = () => {
    throw new Error(
      'cueline: the camera was used while the story was being read. Every cy command belongs inside a step\'s action, because the narration has to be readable without playing anything.',
    );
  };
  return { pointAt: refuse, click: refuse, type: refuse, select: refuse };
}
