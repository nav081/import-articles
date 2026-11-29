import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, errorMessage } from '../../core/api';
import { PermissionDto, RoleDto } from '../../core/models';

@Component({
  selector: 'app-admin-roles',
  imports: [FormsModule],
  template: `
    <h1>Roles & permissions</h1>

    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    <table>
      <thead><tr><th>Role</th><th>Permissions</th><th></th></tr></thead>
      <tbody>
        @for (r of roles(); track r.name) {
          <tr>
            <td><strong>{{ r.name }}</strong><br /><span class="muted">{{ r.description }}</span></td>
            <td class="muted">{{ r.permissions.length }} permissions</td>
            <td>
              <div class="row">
                <button class="btn btn-ghost btn-sm" (click)="edit(r)">Edit</button>
                <button class="btn btn-danger btn-sm" (click)="remove(r)">Delete</button>
              </div>
            </td>
          </tr>
        }
      </tbody>
    </table>

    <form (ngSubmit)="save()" style="max-width: 640px; margin-top: 2rem">
      <h3>{{ editing() ? 'Edit role: ' + editing() : 'New role' }}</h3>
      <div class="field">
        <label for="rname">Name</label>
        <input id="rname" name="rname" [(ngModel)]="name" [disabled]="!!editing()" required />
      </div>
      <div class="field">
        <label for="rdesc">Description</label>
        <input id="rdesc" name="rdesc" [(ngModel)]="description" />
      </div>
      <div class="field">
        <label>Permissions</label>
        <div class="stack">
          @for (p of catalogue(); track p.key) {
            <label class="row" style="align-items: flex-start">
              <input type="checkbox" style="width: auto; margin-top: .3rem" [checked]="selected.has(p.key)" (change)="toggle(p.key, $any($event.target).checked)" />
              <span><code>{{ p.key }}</code><br /><span class="muted">{{ p.description }}</span></span>
            </label>
          }
        </div>
      </div>
      <div class="row">
        <button class="btn" type="submit">{{ editing() ? 'Update role' : 'Create role' }}</button>
        @if (editing()) {
          <button class="btn btn-ghost" type="button" (click)="reset()">Cancel</button>
        }
      </div>
    </form>
  `,
})
export class AdminRoles implements OnInit {
  private readonly api = inject(Api);
  readonly roles = signal<RoleDto[]>([]);
  readonly catalogue = signal<PermissionDto[]>([]);
  readonly editing = signal<string | null>(null);
  readonly message = signal('');
  readonly isError = signal(false);

  name = '';
  description = '';
  selected = new Set<string>();

  ngOnInit(): void {
    this.api.get<PermissionDto[]>('admin/permissions').subscribe((p) => this.catalogue.set(p));
    this.load();
  }

  edit(role: RoleDto): void {
    this.editing.set(role.name);
    this.name = role.name;
    this.description = role.description;
    this.selected = new Set(role.permissions);
  }

  reset(): void {
    this.editing.set(null);
    this.name = '';
    this.description = '';
    this.selected = new Set();
  }

  toggle(key: string, checked: boolean): void {
    checked ? this.selected.add(key) : this.selected.delete(key);
  }

  save(): void {
    const body = { name: this.name, description: this.description, permissions: [...this.selected] };
    const current = this.editing();
    const request = current
      ? this.api.put<RoleDto>(`admin/roles/${encodeURIComponent(current)}`, body)
      : this.api.post<RoleDto>('admin/roles', body);
    request.subscribe({
      next: () => {
        this.reset();
        this.report('Role saved.', false);
        this.load();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  remove(role: RoleDto): void {
    if (!confirm(`Delete role "${role.name}"?`)) return;
    this.api.delete(`admin/roles/${encodeURIComponent(role.name)}`).subscribe({
      next: () => {
        this.report('Role deleted.', false);
        this.load();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  private load(): void {
    this.api.get<RoleDto[]>('admin/roles').subscribe((r) => this.roles.set(r));
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }
}
