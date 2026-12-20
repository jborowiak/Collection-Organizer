import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  template: `
    <h1>Page not found</h1>
    <p>This page does not exist. <a routerLink="/">Go to your collection</a>.</p>
  `,
  styles: `
    :host {
      display: contents;
    }
  `,
})
export class NotFound {}
