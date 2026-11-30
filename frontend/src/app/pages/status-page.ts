import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { HealthStatus } from '../core/models';

interface ServiceCheck {
  name: string;
  up: boolean;
}

@Component({
  selector: 'app-status-page',
  imports: [RouterLink, DatePipe],
  template: `
    <div style="max-width: 560px; margin: 2rem auto">
      <h1>System status</h1>
      @if (checking()) {
        <p class="muted">Checking services…</p>
      } @else if (checks().length) {
        @for (c of checks(); track c.name) {
          <div class="row" style="justify-content: space-between; border-bottom: 1px solid #ddd; padding: .6rem 0">
            <span>{{ c.name }}</span>
            <span class="badge" [class.badge-ok]="c.up" [class.badge-warn]="!c.up">{{ c.up ? 'Operational' : 'Unavailable' }}</span>
          </div>
        }
        <p class="muted" style="font-size: .9rem">
          Last checked {{ checkedAt() | date: 'medium' }}.
          @if (allUp()) { All systems are running. } @else { Some services are unavailable. Orders may be delayed. }
        </p>
      } @else {
        <div class="alert alert-error">The status service could not be reached. The site may be offline.</div>
      }
      <p>
        <button class="btn" type="button" (click)="check()">Check again</button>
        <a routerLink="/" style="margin-left: 1rem">Back to home</a>
      </p>
    </div>
  `,
})
export class StatusPage implements OnInit {
  private readonly http = inject(HttpClient);

  readonly checking = signal(true);
  readonly checks = signal<ServiceCheck[]>([]);
  readonly checkedAt = signal<string | null>(null);
  readonly allUp = signal(false);

  ngOnInit(): void {
    this.check();
  }

  check(): void {
    this.checking.set(true);
    this.http.get<HealthStatus>('/api/health').subscribe({
      next: (h) => this.show(h),
      // A 503 still carries the body, so read the database state from it.
      error: (err) => {
        const body = err?.error as HealthStatus | undefined;
        if (body?.database) this.show(body);
        else this.fail();
      },
    });
  }

  private show(h: HealthStatus): void {
    this.checks.set([
      { name: 'Website', up: true },
      { name: 'API', up: h.api === 'up' },
      { name: 'Database', up: h.database === 'up' },
    ]);
    this.checkedAt.set(h.checkedAt);
    this.allUp.set(h.status === 'ok');
    this.checking.set(false);
  }

  private fail(): void {
    this.checks.set([]);
    this.checking.set(false);
  }
}
