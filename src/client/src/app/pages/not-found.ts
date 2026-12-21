import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TPipe } from '../i18n/t.pipe';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink, TPipe],
  template: `
    <h1>{{ 'notFound.title' | t }}</h1>
    <p>{{ 'notFound.text' | t }} <a routerLink="/">{{ 'notFound.link' | t }}</a>.</p>
  `,
  styles: `
    :host {
      display: contents;
    }
  `,
})
export class NotFound {}
