import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, errorMessage } from '../../core/api';
import { AuthService } from '../../core/auth';
import { Category, Perm } from '../../core/models';

@Component({
  selector: 'app-admin-catalog',
  imports: [FormsModule],
  template: `
    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    @if (auth.has(perm.categoriesManage)) {
      <h1>Categories</h1>
      <table>
        <thead><tr><th>Name</th><th>Slug</th><th></th></tr></thead>
        <tbody>
          @for (c of categories(); track c.id) {
            <tr>
              <td>{{ c.name }}</td>
              <td class="muted">{{ c.slug }}</td>
              <td>
                <div class="row">
                  <button class="btn btn-ghost btn-sm" (click)="editCategory(c)">Edit</button>
                  <button class="btn btn-danger btn-sm" (click)="deleteCategory(c)">Delete</button>
                </div>
              </td>
            </tr>
          }
        </tbody>
      </table>
      <form (ngSubmit)="saveCategory()" style="max-width: 520px; margin-top: 1rem">
        <h3>{{ categoryId ? 'Edit category' : 'Add category' }}</h3>
        <div class="field">
          <label for="cname">Name</label>
          <input id="cname" name="cname" [(ngModel)]="categoryName" required />
        </div>
        <div class="field">
          <label for="cdesc">Description</label>
          <input id="cdesc" name="cdesc" [(ngModel)]="categoryDescription" />
        </div>
        <button class="btn" type="submit">{{ categoryId ? 'Update' : 'Add' }}</button>
        @if (categoryId) {
          <button class="btn btn-ghost" type="button" (click)="resetCategory()">Cancel</button>
        }
      </form>
    }

    @if (!auth.has(perm.categoriesManage)) {
      <p class="muted">You do not have permission to manage categories.</p>
    }
  `,
})
export class AdminCatalog implements OnInit {
  private readonly api = inject(Api);
  protected readonly auth = inject(AuthService);
  protected readonly perm = Perm;

  readonly categories = signal<Category[]>([]);
  readonly message = signal('');
  readonly isError = signal(false);

  categoryId: string | null = null;
  categoryName = '';
  categoryDescription = '';

  ngOnInit(): void {
    if (this.auth.has(Perm.categoriesManage)) this.loadCategories();
  }

  editCategory(c: Category): void {
    this.categoryId = c.id;
    this.categoryName = c.name;
    this.categoryDescription = c.description;
  }

  resetCategory(): void {
    this.categoryId = null;
    this.categoryName = '';
    this.categoryDescription = '';
  }

  saveCategory(): void {
    const body = { name: this.categoryName, description: this.categoryDescription };
    const request = this.categoryId
      ? this.api.put(`categories/${this.categoryId}`, body)
      : this.api.post('categories', body);
    request.subscribe({
      next: () => {
        this.resetCategory();
        this.report('Category saved.', false);
        this.loadCategories();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  deleteCategory(c: Category): void {
    if (!confirm(`Delete category "${c.name}"?`)) return;
    this.api.delete(`categories/${c.id}`).subscribe({
      next: () => {
        this.report('Category deleted.', false);
        this.loadCategories();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }

  private loadCategories(): void {
    this.api.get<Category[]>('categories').subscribe((c) => this.categories.set(c));
  }
}
