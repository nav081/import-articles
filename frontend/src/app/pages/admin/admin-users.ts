import { Component, OnInit, inject, signal } from '@angular/core';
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
    <h1>Members</h1>

    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    <table>
      <thead>
        <tr><th>Member</th><th>Roles</th><th>Active</th><th></th></tr>
      </thead>
      <tbody>
        @for (u of rows(); track u.id) {
          <tr>
            <td>
              <strong>{{ u.displayName }}</strong><br />
              <span class="muted">{{ u.email }}</span>
            </td>
            <td>
              <div class="checks">
                @for (r of roles(); track r.name) {
                  <label>
                    <input type="checkbox" [checked]="u.roles.includes(r.name)" (change)="toggleRole(u, r.name, $any($event.target).checked)" />
                    {{ r.name }}
                  </label>
                }
              </div>
            </td>
            <td>
              <input type="checkbox" style="width: auto" [checked]="u.isActive" (change)="u.isActive = $any($event.target).checked" />
            </td>
            <td><button class="btn btn-sm" (click)="save(u)">Save</button></td>
          </tr>
        } @empty {
          <tr><td colspan="4" class="muted">No members yet.</td></tr>
        }
      </tbody>
    </table>
  `,
})
export class AdminUsers implements OnInit {
  private readonly api = inject(Api);
  readonly rows = signal<UserRow[]>([]);
  readonly roles = signal<RoleDto[]>([]);
  readonly message = signal('');
  readonly isError = signal(false);

  ngOnInit(): void {
    this.api.get<RoleDto[]>('admin/roles').subscribe((r) => this.roles.set(r));
    this.api.get<UserDto[]>('admin/users').subscribe((users) => this.rows.set(users.map((u) => ({ ...u, roles: [...u.roles] }))));
  }

  toggleRole(user: UserRow, role: string, checked: boolean): void {
    user.roles = checked ? [...user.roles, role] : user.roles.filter((r) => r !== role);
  }

  save(user: UserRow): void {
    this.api
      .put<UserDto>(`admin/users/${user.id}`, { displayName: null, roles: user.roles, isActive: user.isActive })
      .subscribe({
        next: () => this.report(`Saved ${user.email}.`, false),
        error: (err) => this.report(errorMessage(err), true),
      });
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }
}
