import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Api, errorMessage } from '../../core/api';
import { AuditEntry } from '../../core/models';

@Component({
  selector: 'app-admin-audit',
  imports: [DatePipe],
  template: `
    <h1>Audit log</h1>
    @if (error()) {
      <div class="alert alert-error">{{ error() }}</div>
    }
    <div class="table-wrap">
      <table>
        <thead>
          <tr><th>When</th><th>Actor</th><th>Action</th><th>Target</th><th>Details</th></tr>
        </thead>
        <tbody>
          @for (e of entries(); track e.id) {
            <tr>
              <td>{{ e.at | date: 'medium' }}</td>
              <td>{{ e.actorEmail }}</td>
              <td>{{ e.action }}</td>
              <td class="small">{{ e.target }}</td>
              <td class="small">{{ e.details }}</td>
            </tr>
          } @empty {
            <tr><td colspan="5" class="muted">No audit entries yet.</td></tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class AdminAudit implements OnInit {
  private readonly api = inject(Api);
  readonly entries = signal<AuditEntry[]>([]);
  readonly error = signal('');

  ngOnInit(): void {
    this.api.get<AuditEntry[]>('admin/audit-log').subscribe({
      next: (e) => this.entries.set(e),
      error: (err) => this.error.set(errorMessage(err)),
    });
  }
}
