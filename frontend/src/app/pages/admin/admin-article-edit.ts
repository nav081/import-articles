import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { Api, errorMessage } from '../../core/api';
import { Article, ArticleImage, ArticleRequest, Category, FaqItem, PriceTier } from '../../core/models';

@Component({
  selector: 'app-admin-article-edit',
  imports: [FormsModule, RouterLink],
  template: `
    <div class="page-head">
      <h1>{{ id ? 'Edit item' : 'New item' }}</h1>
      <a routerLink="/admin/articles" class="muted">← Back to articles</a>
    </div>

    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    <form (ngSubmit)="save()" class="item-form">
      <div class="field"><label for="title">Title</label><input id="title" name="title" [(ngModel)]="form.title" required /></div>
      <div class="field"><label for="summary">Summary</label><textarea id="summary" name="summary" rows="2" [(ngModel)]="form.summary"></textarea></div>
      <div class="field">
        <label for="category">Category</label>
        <select id="category" name="category" [(ngModel)]="form.categoryId" required>
          <option value="" disabled>Choose a category</option>
          @for (c of categories(); track c.id) {
            <option [value]="c.id">{{ c.name }}</option>
          }
        </select>
      </div>
      <div class="field"><label for="tags">Tags (comma separated)</label><input id="tags" name="tags" [(ngModel)]="tagsText" /></div>
      <div class="field"><label for="content">Content (HTML)</label><textarea id="content" name="content" rows="10" [(ngModel)]="form.content"></textarea></div>

      <h3>Price tiers (makes the item buyable)</h3>
      <p class="muted small">Leave empty for a plain article. When tiers are set, the first must start at 1 pc and minimums must be unique.</p>
      @for (t of form.priceTiers; track $index) {
        <div class="row">
          <input type="number" min="1" placeholder="Min pcs" [name]="'tmin' + $index" [(ngModel)]="t.minQuantity" />
          <input type="number" min="0" step="0.01" placeholder="Unit price (₹)" [name]="'tprice' + $index" [(ngModel)]="t.unitPriceInr" />
          <button type="button" class="btn btn-ghost btn-sm" (click)="removeTier($index)">Remove</button>
        </div>
      }
      <button type="button" class="btn btn-ghost btn-sm" (click)="addTier()">Add tier</button>

      <h3>Attributes &amp; FAQs</h3>
      <div class="field"><label for="attributes">Attributes (one per line)</label><textarea id="attributes" name="attributes" rows="4" [(ngModel)]="attributesText"></textarea></div>
      @for (f of form.faqs; track $index) {
        <div class="stack">
          <input placeholder="Question" [name]="'fq' + $index" [(ngModel)]="f.question" />
          <textarea placeholder="Answer" [name]="'fa' + $index" [(ngModel)]="f.answer"></textarea>
          <button type="button" class="btn btn-ghost btn-sm" (click)="removeFaq($index)">Remove FAQ</button>
        </div>
      }
      <button type="button" class="btn btn-ghost btn-sm" (click)="addFaq()">Add FAQ</button>

      <h3>Supplier &amp; logistics (admin only, never shown to buyers)</h3>
      <div class="field"><label for="supplier">Supplier name</label><input id="supplier" name="supplier" [(ngModel)]="form.supplierName" /></div>
      <div class="field"><label for="location">Supplier location</label><input id="location" name="location" [(ngModel)]="form.supplierLocation" /></div>
      <div class="field"><label for="hs">HS code</label><input id="hs" name="hs" [(ngModel)]="form.hsCode" /></div>
      <div class="field"><label for="weight">Weight per unit (kg)</label><input id="weight" name="weight" type="number" min="0" step="0.001" [(ngModel)]="form.weightKgPerUnit" /></div>
      <div class="field"><label for="cbm">Volume per unit (CBM)</label><input id="cbm" name="cbm" type="number" min="0" step="0.000001" [(ngModel)]="form.cbmPerUnit" /></div>
      <div class="field"><label for="seaRate">Sea freight rate (₹ per CBM, blank = global)</label><input id="seaRate" name="seaRate" type="number" min="0" step="1" [(ngModel)]="form.seaRatePerCbmInr" /></div>
      <div class="field"><label for="airRate">Air freight rate (₹ per kg, blank = global)</label><input id="airRate" name="airRate" type="number" min="0" step="1" [(ngModel)]="form.airRatePerKgInr" /></div>
      <div class="field"><label for="sold">Sold count (display)</label><input id="sold" name="sold" type="number" min="0" [(ngModel)]="form.soldCount" /></div>

      <div class="row" style="margin-top: 1rem">
        <button class="btn" type="submit" [disabled]="busy()">{{ id ? 'Save changes' : 'Create item' }}</button>
      </div>
    </form>

    <h3 style="margin-top: 2rem">Images</h3>
    <p class="muted small">JPEG, PNG or WebP, up to 5 MB each, 10 images in total. The first image is the cover.</p>
    @if (id) {
      <div class="image-grid">
        @for (img of images(); track img.id) {
          <div class="image-item">
            <img [src]="img.url" alt="" />
            <button type="button" class="btn btn-danger btn-sm" (click)="removeImage(img.id)">Delete</button>
          </div>
        } @empty {
          <p class="muted">No images yet.</p>
        }
      </div>
    }
    <div class="row" style="margin-top: .75rem">
      <input type="file" multiple accept="image/jpeg,image/png,image/webp" (change)="onFilesPicked($event)" />
      @if (id) {
        <button type="button" class="btn" [disabled]="!pickedFiles.length || busy()" (click)="uploadImages()">Upload</button>
      }
    </div>
    @if (!id && pickedFiles.length) {
      <p class="muted small">{{ pickedFiles.length }} image(s) will be uploaded when you create the item.</p>
    }
  `,
  styles: [`
    .item-form { max-width: 720px; }
    .image-grid { display: flex; flex-wrap: wrap; gap: .75rem; }
    .image-item { width: 140px; display: grid; gap: .4rem; }
    .image-item img { width: 140px; height: 140px; object-fit: cover; border: 1px solid #ddd; }
  `],
})
export class AdminArticleEdit implements OnInit {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly categories = signal<Category[]>([]);
  readonly images = signal<ArticleImage[]>([]);
  readonly message = signal('');
  readonly isError = signal(false);
  readonly busy = signal(false);

  id: string | null = null;
  attributesText = '';
  tagsText = '';
  pickedFiles: File[] = [];

  form: ArticleRequest = this.emptyForm();

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    const categories = this.api.get<Category[]>('categories');
    if (id && id !== 'new') {
      forkJoin({ categories, article: this.api.get<Article>(`articles/manage/${id}`) }).subscribe({
        next: ({ categories: list, article }) => {
          this.categories.set(list);
          this.load(article);
        },
        error: (err) => this.report(errorMessage(err, 'Could not load this item.'), true),
      });
    } else {
      categories.subscribe((c) => this.categories.set(c));
    }
  }

  addTier(): void {
    const last = this.form.priceTiers[this.form.priceTiers.length - 1];
    const next: PriceTier = { minQuantity: (last?.minQuantity ?? 0) + 50, unitPriceInr: 0 };
    this.form.priceTiers.push(next);
  }

  removeTier(index: number): void {
    this.form.priceTiers.splice(index, 1);
  }

  addFaq(): void {
    this.form.faqs.push({ question: '', answer: '' });
  }

  removeFaq(index: number): void {
    this.form.faqs.splice(index, 1);
  }

  save(): void {
    const body: ArticleRequest = {
      ...this.form,
      tags: this.tagsText.split(',').map((t) => t.trim()).filter(Boolean),
      attributes: this.attributesText.split('\n').map((a) => a.trim()).filter(Boolean),
      faqs: this.form.faqs.filter((f: FaqItem) => f.question.trim() && f.answer.trim()),
      priceTiers: [...this.form.priceTiers].sort((a, b) => a.minQuantity - b.minQuantity),
    };
    this.busy.set(true);
    const request = this.id
      ? this.api.put<Article>(`articles/manage/${this.id}`, body)
      : this.api.post<Article>('articles/manage', body);
    request.subscribe({
      next: (a) => {
        if (!this.id) {
          this.createdWithFiles(a);
          return;
        }
        this.busy.set(false);
        this.report('Saved.', false);
        this.load(a);
      },
      error: (err) => {
        this.busy.set(false);
        this.report(errorMessage(err), true);
      },
    });
  }

  onFilesPicked(event: Event): void {
    this.pickedFiles = Array.from((event.target as HTMLInputElement).files ?? []);
  }

  uploadImages(): void {
    if (!this.id || !this.pickedFiles.length) return;
    this.busy.set(true);
    this.sendFiles(this.id, (a) => {
      this.busy.set(false);
      this.report('Images uploaded.', false);
      this.load(a);
    });
  }

  removeImage(imageId: string): void {
    if (!this.id || !confirm('Delete this image?')) return;
    this.api.delete(`articles/manage/${this.id}/images/${imageId}`).subscribe({
      next: () => this.api.get<Article>(`articles/manage/${this.id}`).subscribe((a) => this.load(a)),
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  /** Staged files from the Add page are uploaded right after the item is created, then the editor reopens on it. */
  private createdWithFiles(created: Article): void {
    if (!this.pickedFiles.length) {
      this.busy.set(false);
      this.router.navigate(['/admin/articles', created.id]);
      return;
    }
    this.sendFiles(created.id, () => {
      this.busy.set(false);
      this.router.navigate(['/admin/articles', created.id]);
    }, () => {
      this.busy.set(false);
      this.router.navigate(['/admin/articles', created.id]);
    });
  }

  private sendFiles(id: string, done: (a: Article) => void, failed?: () => void): void {
    const data = new FormData();
    for (const file of this.pickedFiles) data.append('files', file);
    this.api.post<Article>(`articles/manage/${id}/images`, data).subscribe({
      next: (a) => {
        this.pickedFiles = [];
        done(a);
      },
      error: (err) => {
        this.busy.set(false);
        this.report(errorMessage(err), true);
        failed?.();
      },
    });
  }

  private load(a: Article): void {
    this.id = a.id;
    this.images.set(a.images);
    this.tagsText = (a.tags ?? []).join(', ');
    this.attributesText = (a.attributes ?? []).join('\n');
    this.form = {
      title: a.title,
      summary: a.summary ?? '',
      content: a.content ?? '',
      categoryId: a.categoryId,
      tags: a.tags ?? [],
      priceTiers: (a.priceTiers ?? []).map((t) => ({ ...t })),
      attributes: a.attributes ?? [],
      faqs: (a.faqs ?? []).map((f) => ({ ...f })),
      supplierName: a.supplierName ?? '',
      supplierLocation: a.supplierLocation ?? '',
      hsCode: a.hsCode ?? '',
      weightKgPerUnit: a.weightKgPerUnit ?? 0,
      cbmPerUnit: a.cbmPerUnit ?? 0,
      seaRatePerCbmInr: a.seaRatePerCbmInr,
      airRatePerKgInr: a.airRatePerKgInr,
      soldCount: a.soldCount ?? 0,
    };
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }

  private emptyForm(): ArticleRequest {
    return {
      title: '',
      summary: '',
      content: '',
      categoryId: '',
      tags: [],
      priceTiers: [],
      attributes: [],
      faqs: [],
      supplierName: '',
      supplierLocation: '',
      hsCode: '',
      weightKgPerUnit: 0,
      cbmPerUnit: 0,
      soldCount: 0,
    };
  }
}
