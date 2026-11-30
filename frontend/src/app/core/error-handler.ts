import { ErrorHandler, Injectable, Injector, inject } from '@angular/core';
import { Router } from '@angular/router';

/**
 * Catches unhandled errors in the browser, logs them, and sends the visitor to the error page.
 * Router is resolved lazily so error handling cannot create a circular dependency at startup.
 */
@Injectable()
export class AppErrorHandler implements ErrorHandler {
  private readonly injector = inject(Injector);

  handleError(error: unknown): void {
    console.error(error);
    const router = this.injector.get(Router);
    if (!router.url.startsWith('/error')) void router.navigateByUrl('/error');
  }
}
