import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Api, errorMessage } from '../../core/api';
import { RoleDto, UserDto } from '../../core/models';

interface UserRow {
  id: string;
  email: string;
  displayName: string;
  isActive: boolean;
  roles: string[];
}

@Component({
  selector: 'app-admin-users',
  template: `
    <div class="page-head">
      <h1>Members</h1>
      <input class="search-input" placeholder="Search name or email" [value]="query()" (input)="query.set($any($event.target).value)" />
    </div>

    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    <div class="table-wrap">
      <table>
        <thead>
          <tr><th>Member</th><th>Roles</th><th>Active</th><th></th></tr>
        </thead>
        <tbody>
          @for (u of filtered(); track u.id) {
            <tr>
              <td>
                <div class="row">
                  <span class="avatar">{{ initials(u) }}</span>
                  <div>
                    <strong>{{ u.displayName }}</strong><br />
                    <span class="muted small">{{ u.email }}</span>
                  </div>
                </div>
              </td>
              <td>
                @for (r of roles(); track r.name) {
                  <label class="pill" [class.on]="u.roles.includes(r.name)">
                    <input type="checkbox" style="width: auto" [checked]="u.roles.includes(r.name)" (change)="toggleRole(u, r.name, $any($event.target).checked)" />
                    {{ r.name }}
                  </label>
                }
              </td>
              <td>
                <input type="checkbox" style="width: auto" [checked]="u.isActive" (change)="u.isActive = $any($event.target).checked" />
              </td>
              <td>
                <div class="row">
                  @if (isDirty(u)) { <span class="dirty">Unsaved</span> }
                  <button class="btn btn-sm" [disabled]="!isDirty(u)" (click)="save(u)">Save</button>
                </div>
              </td>
            </tr>
          } @empty {
            <tr><td colspan="4" class="muted">No members found.</td></tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class AdminUsers implements OnInit {
  private readonly api = inject(Api);
  readonly rows = signal<UserRow[]>([]);
  readonly roles = signal<RoleDto[]>([]);
  readonly query = signal('');
  readonly message = signal('');
  readonly isError = signal(false);
  private readonly saved = new Map<string, string>();

  readonly filtered = computed(() => {
    const q = this.query().trim().toLowerCase();
    if (!q) return this.rows();
    return this.rows().filter((u) => `${u.displayName} ${u.email}`.toLowerCase().includes(q));
  });

  ngOnInit(): void {
    this.api.get<RoleDto[]>('admin/roles').subscribe((r) => this.roles.set(r));
    this.api.get<UserDto[]>('admin/users').subscribe((users) => {
      users.forEach((u) => this.saved.set(u.id, this.snapshot(u)));
      this.rows.set(users.map((u) => ({ ...u, roles: [...u.roles] })));
    });
  }

  initials(u: UserRow): string {
    return (u.displayName || u.email).split(/\s+/).slice(0, 2).map((p) => p[0]?.toUpperCase() ?? '').join('');
  }

  isDirty(u: UserRow): boolean {
    return this.saved.get(u.id) !== this.snapshot(u);
  }

  toggleRole(user: UserRow, role: string, checked: boolean): void {
    user.roles = checked ? [...user.roles, role] : user.roles.filter((r) => r !== role);
  }

  save(user: UserRow): void {
    this.api
      .put<UserDto>(`admin/users/${user.id}`, { displayName: null, roles: user.roles, isActive: user.isActive })
      .subscribe({
        next: () => {
          this.saved.set(user.id, this.snapshot(user));
          this.report(`Saved ${user.email}.`, false);
        },
        error: (err) => this.report(errorMessage(err), true),
      });
  }

  private snapshot(u: { roles: string[]; isActive: boolean }): string {
    return JSON.stringify([[...u.roles].sort(), u.isActive]);
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }
}

