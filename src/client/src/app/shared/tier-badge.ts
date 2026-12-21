import { Component, computed, input } from '@angular/core';
import { ConfidenceTier } from '../api/models';
import { TPipe } from '../i18n/t.pipe';

/** The confidence level of a candidate (FR-23). */
@Component({
  selector: 'app-tier-badge',
  imports: [TPipe],
  template: `<span class="tier" [class]="tier().toLowerCase()"><span class="dot" aria-hidden="true"></span>{{ text() | t }}</span>`,
  styles: `
    :host {
      display: contents;
    }

    .tier {
      display: inline-flex;
      align-items: center;
      gap: 0.35rem;
      padding: 0.1rem 0.55rem;
      border-radius: 1rem;
      font-size: 0.8rem;
      font-weight: 600;
      white-space: nowrap;
    }

    .dot {
      width: 0.6rem;
      height: 0.6rem;
      border-radius: 50%;
    }

    .high {
      background: #dcf3e3;
      color: #14532d;
    }

    .high .dot {
      background: #16a34a;
    }

    .medium {
      background: #fdf1cf;
      color: #713f12;
    }

    .medium .dot {
      background: #eab308;
    }

    .low {
      background: #eef1f1;
      color: #4b5563;
    }

    .low .dot {
      background: #fff;
      border: 1px solid #9ca3af;
    }
  `,
})
export class TierBadge {
  readonly tier = input.required<ConfidenceTier>();

  protected readonly text = computed(() => {
    switch (this.tier()) {
      case 'High':
        return 'match.high';
      case 'Medium':
        return 'match.medium';
      default:
        return 'match.low';
    }
  });
}
