import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { headingId } from '../blog/article';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { PageMetadataService } from '../page-metadata.service';
import { GLOSSARY } from './glossary.data';

@Component({
  selector: 'app-glossary',
  imports: [RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrls: ['../marketing.css', './glossary.css'],
  template: `
    <app-marketing-header />

    <main class="marketing-page">
      <h1>Scrum and delivery glossary</h1>
      <p>
        {{ terms.length }} terms from Scrum, Kanban and software delivery, each explained in two or three sentences. Where the Scrum Guide says
        something different from what most people believe, it says so.
      </p>

      <dl class="glossary">
        @for (entry of terms; track entry.term) {
          <div [id]="id(entry.term)">
            <dt>{{ entry.term }}</dt>
            <dd>
              {{ entry.definition }}
              @if (entry.link; as link) {
                <a [routerLink]="link.path">{{ link.label }}</a>
              }
            </dd>
          </div>
        }
      </dl>

      <p>
        Definitions of Scrum terms follow the <a href="https://scrumguides.org/scrum-guide.html" rel="noopener">Scrum Guide</a> (2020), flow terms
        the <a href="https://kanbanguides.org/the-kanban-guide/2025.5/" rel="noopener">Kanban Guide</a> (2025). Is a term missing or explained
        badly? <a routerLink="/contact">Write to me.</a>
      </p>
    </main>

    <app-footer />
  `
})
export class GlossaryComponent {
  protected readonly terms = GLOSSARY;
  protected readonly id = headingId;

  constructor() {
    inject(PageMetadataService).apply({
      title: 'Scrum and delivery glossary - ScrumPulse',
      description: 'Scrum, Kanban and delivery terms in plain English, from acceptance criteria to work in progress, with links to articles that go further.',
      path: '/glossary'
    });
  }
}
