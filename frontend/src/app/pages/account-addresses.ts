import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, errorMessage } from '../core/api';
import { AddressRequest, UserAddress } from '../core/models';

const MAX_ADDRESSES = 10;

const EMPTY_DRAFT: AddressRequest = {
  label: '',
  fullName: '',
  phone: '',
  line1: '',
  line2: '',
  city: '',
  state: '',
  pincode: '',
  isDefault: false,
};

@Component({
  selector: 'app-account-addresses',
  imports: [FormsModule, RouterLink],
  template: `
    <p class="muted"><a routerLink="/account">← Your account</a></p>
    <h1>Your addresses</h1>
    <p class="muted">Pick one of these when you buy a product. You can save up to {{ maxAddresses }}.</p>

    @if (error()) {
      <div class="alert alert-error">{{ error() }}</div>
    }

    <div class="address-grid">
      @for (a of addresses(); track a.id) {
        <div class="card address-card">
          <div class="row-between">
            <strong>{{ a.label || 'Address' }}</strong>
            @if (a.isDefault) {
              <span class="badge badge-ok">Default</span>
            }
          </div>
          <p>{{ a.fullName }}<br />{{ a.phone }}</p>
          <p class="muted">
            {{ a.line1 }}@if (a.line2) {, {{ a.line2 }}}<br />
            {{ a.city }}, {{ a.state }} {{ a.pincode }}
          </p>
          <div class="actions">
            <button class="btn btn-ghost btn-sm" (click)="edit(a)">Edit</button>
            @if (!a.isDefault) {
              <button class="btn btn-ghost btn-sm" (click)="makeDefault(a)">Set as default</button>
            }
            <button class="btn btn-danger btn-sm" (click)="remove(a)">Remove</button>
          </div>
        </div>
      } @empty {
        @if (!loading()) {
          <p class="muted">You have no saved addresses yet.</p>
        }
      }
    </div>

    @if (formOpen()) {
      <section class="card address-form">
        <h2>{{ editingId() ? 'Edit address' : 'Add a new address' }}</h2>
        <form (ngSubmit)="save()" class="form-grid">
          <label>Label
            <input name="label" [(ngModel)]="draft.label" placeholder="Home, Office…" maxlength="40" />
          </label>
          <label>Full name
            <input name="fullName" [(ngModel)]="draft.fullName" required maxlength="120" />
          </label>
          <label>Phone
            <input name="phone" [(ngModel)]="draft.phone" required maxlength="20" />
          </label>
          <label class="wide">Address line 1
            <input name="line1" [(ngModel)]="draft.line1" required maxlength="200" />
          </label>
          <label class="wide">Address line 2 <span class="muted">(optional)</span>
            <input name="line2" [(ngModel)]="draft.line2" maxlength="200" />
          </label>
          <label>City
            <input name="city" [(ngModel)]="draft.city" required maxlength="80" />
          </label>
          <label>State
            <input name="state" [(ngModel)]="draft.state" required maxlength="80" />
          </label>
          <label>PIN code
            <input name="pincode" [(ngModel)]="draft.pincode" required pattern="[0-9]{6}" placeholder="6 digits" />
          </label>
          <label class="check">
            <input type="checkbox" name="isDefault" [(ngModel)]="draft.isDefault" />
            Make this my default address
          </label>
          <div class="wide actions">
            <button class="btn" type="submit" [disabled]="saving()">{{ saving() ? 'Saving…' : 'Save address' }}</button>
            <button class="btn btn-ghost" type="button" (click)="closeForm()">Cancel</button>
          </div>
        </form>
      </section>
    } @else if (addresses().length < maxAddresses) {
      <button class="btn" (click)="openNew()">Add a new address</button>
    } @else {
      <p class="muted">You have reached the limit of {{ maxAddresses }} addresses. Remove one to add another.</p>
    }
  `,
})
export class AccountAddresses implements OnInit {
  private readonly api = inject(Api);

  protected readonly maxAddresses = MAX_ADDRESSES;
  readonly addresses = signal<UserAddress[]>([]);
  readonly loading = signal(true);
  readonly formOpen = signal(false);
  readonly editingId = signal<string | null>(null);
  readonly saving = signal(false);
  readonly error = signal('');

  protected draft: AddressRequest = { ...EMPTY_DRAFT };

  ngOnInit(): void {
    this.load();
  }

  openNew(): void {
    this.draft = { ...EMPTY_DRAFT, isDefault: this.addresses().length === 0 };
    this.editingId.set(null);
    this.error.set('');
    this.formOpen.set(true);
  }

  edit(a: UserAddress): void {
    this.draft = { label: a.label, fullName: a.fullName, phone: a.phone, line1: a.line1, line2: a.line2, city: a.city, state: a.state, pincode: a.pincode, isDefault: a.isDefault };
    this.editingId.set(a.id);
    this.error.set('');
    this.formOpen.set(true);
  }

  closeForm(): void {
    this.formOpen.set(false);
    this.editingId.set(null);
  }

  save(): void {
    this.saving.set(true);
    this.error.set('');
    const id = this.editingId();
    const request = id
      ? this.api.put<UserAddress>(`me/addresses/${id}`, this.draft)
      : this.api.post<UserAddress>('me/addresses', this.draft);
    request.subscribe({
      next: () => {
        this.saving.set(false);
        this.closeForm();
        this.load();
      },
      error: (err) => {
        this.saving.set(false);
        this.error.set(errorMessage(err));
      },
    });
  }

  makeDefault(a: UserAddress): void {
    this.error.set('');
    this.api.post(`me/addresses/${a.id}/default`).subscribe({
      next: () => this.load(),
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  remove(a: UserAddress): void {
    if (!window.confirm(`Remove the address "${a.label || a.line1}"?`)) return;
    this.error.set('');
    this.api.delete(`me/addresses/${a.id}`).subscribe({
      next: () => {
        if (this.editingId() === a.id) this.closeForm();
        this.load();
      },
      error: (err) => this.error.set(errorMessage(err)),
    });
  }

  private load(): void {
    this.api.get<UserAddress[]>('me/addresses').subscribe({
      next: (list) => {
        this.addresses.set(list);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }
}
