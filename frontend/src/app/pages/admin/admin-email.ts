import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Api, errorMessage } from '../../core/api';
import { EmailSettings, UpdateEmailSettingsRequest } from '../../core/models';

@Component({
  selector: 'app-admin-email',
  imports: [FormsModule, DatePipe],
  template: `
    <h1>Email settings</h1>
    <p class="muted">The mail server used to send password reset codes. Saved here, stored in the database, and used immediately without a restart.</p>

    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    <section class="card" style="margin-top: 1rem; max-width: 620px">
      <div class="row" style="justify-content: space-between">
        <h3 style="margin: 0">SMTP server</h3>
        @if (settings()?.ready) {
          <span class="badge badge-ok">Ready to send</span>
        } @else {
          <span class="badge badge-warn">Not configured</span>
        }
      </div>
      @if (settings()?.updatedAt; as updated) {
        <p class="muted" style="font-size: .9rem">Last saved {{ updated | date: 'medium' }}</p>
      }

      <form (ngSubmit)="save()">
        <div class="field">
          <label for="email-host">Host</label>
          <input id="email-host" name="host" [(ngModel)]="form.host" placeholder="smtp.gmail.com" />
        </div>
        <div class="field">
          <label for="email-port">Port</label>
          <input id="email-port" name="port" type="number" [(ngModel)]="form.port" min="1" max="65535" />
        </div>
        <label class="row"><input type="checkbox" name="ssl" [(ngModel)]="form.enableSsl" /> Use SSL/TLS</label>
        <div class="field">
          <label for="email-user">Username</label>
          <input id="email-user" name="userName" [(ngModel)]="form.userName" autocomplete="off" />
        </div>
        <div class="field">
          <label for="email-pass">Password</label>
          <input
            id="email-pass"
            name="password"
            type="password"
            autocomplete="new-password"
            [placeholder]="settings()?.hasPassword ? 'Saved (leave blank to keep)' : 'Paste app password'"
            [(ngModel)]="form.password" />
        </div>
        <div class="field">
          <label for="email-from">From address</label>
          <input id="email-from" name="fromAddress" [(ngModel)]="form.fromAddress" placeholder="Defaults to the username" />
        </div>
        <div class="field">
          <label for="email-name">From name</label>
          <input id="email-name" name="fromName" [(ngModel)]="form.fromName" />
        </div>
        <label class="row">
          <input type="checkbox" name="fallback" [(ngModel)]="form.consoleFallback" />
          Write codes to the API log when email is not configured (development only)
        </label>
        <button class="btn" type="submit">Save email settings</button>
      </form>
    </section>

    <section class="card" style="margin-top: 1rem; max-width: 620px">
      <h3 style="margin-top: 0">Send a test email</h3>
      <p class="muted" style="font-size: .9rem">Saves nothing. Uses the settings currently saved above.</p>
      <form (ngSubmit)="sendTest()" class="row">
        <input name="testTo" type="email" [(ngModel)]="testTo" placeholder="you@example.com" aria-label="Test recipient" />
        <button class="btn" type="submit" [disabled]="sending()">Send test</button>
      </form>
    </section>
  `,
})
export class AdminEmail implements OnInit {
  private readonly api = inject(Api);

  readonly settings = signal<EmailSettings | null>(null);
  readonly message = signal('');
  readonly isError = signal(false);
  readonly sending = signal(false);

  form: UpdateEmailSettingsRequest & { password: string } = this.emptyForm();
  testTo = '';

  ngOnInit(): void {
    this.api.get<EmailSettings>('admin/email').subscribe((s) => this.apply(s));
  }

  save(): void {
    const body: UpdateEmailSettingsRequest = {
      ...this.form,
      port: Number(this.form.port),
      password: this.form.password || null,
    };
    this.api.put<EmailSettings>('admin/email', body).subscribe({
      next: (s) => {
        this.apply(s);
        this.report('Email settings saved.', false);
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  sendTest(): void {
    this.sending.set(true);
    this.api.post<{ message: string }>('admin/email/test', { to: this.testTo.trim() }).subscribe({
      next: (r) => {
        this.sending.set(false);
        this.report(r.message, false);
      },
      error: (err) => {
        this.sending.set(false);
        this.report(errorMessage(err, 'The test email could not be sent.'), true);
      },
    });
  }

  private apply(s: EmailSettings): void {
    this.settings.set(s);
    this.form = {
      host: s.host,
      port: s.port,
      enableSsl: s.enableSsl,
      userName: s.userName,
      password: '',
      fromAddress: s.fromAddress,
      fromName: s.fromName,
      consoleFallback: s.consoleFallback,
    };
  }

  private emptyForm(): UpdateEmailSettingsRequest & { password: string } {
    return {
      host: '', port: 587, enableSsl: true, userName: '', password: '',
      fromAddress: '', fromName: 'Import Articles', consoleFallback: true,
    };
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }
}
