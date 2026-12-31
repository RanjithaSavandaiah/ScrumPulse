import { Component, ViewEncapsulation, input } from '@angular/core';
import { AdBannerComponent } from '../../core/components/ad-banner/ad-banner.component';
import { Article, headingId } from './article';

const SECTIONS_BEFORE_AD = 3;

/**
 * Articles are HTML strings from this repository, never from a user, and Angular cleans them as well. Component styles do
 * not reach them, that is why there is no encapsulation.
 */
@Component({
  selector: 'app-article-content',
  imports: [AdBannerComponent],
  styleUrl: './article-content.css',
  encapsulation: ViewEncapsulation.None,
  template: `
    <div class="article-body">
      <!-- eslint-disable-next-line local/no-raw-html -- see above -->
      <div [innerHTML]="article().intro"></div>

      <aside class="article-key-points" aria-label="In short">
        <h2>In short</h2>
        <ul>
          @for (point of article().keyPoints; track point) {
            <li>{{ point }}</li>
          }
        </ul>
      </aside>

      <nav class="article-contents" aria-label="Contents">
        <h2>Contents</h2>
        <ol>
          @for (section of article().sections; track section.heading) {
            <li><a [href]="path() + '#' + id(section.heading)">{{ section.heading }}</a></li>
          }
        </ol>
      </nav>

      @for (section of article().sections; track section.heading; let index = $index) {
        <section>
          <h2 [id]="id(section.heading)">{{ section.heading }}</h2>
          <!-- eslint-disable-next-line local/no-raw-html -- see above -->
          <div [innerHTML]="section.html"></div>
        </section>
        @if (index + 1 === sectionsBeforeAd) {
          <app-ad-banner />
        }
      }

      <section class="article-sources">
        <h2 id="sources">Sources and further reading</h2>
        <ul>
          @for (source of article().sources; track source.url) {
            <li><a [href]="source.url" target="_blank" rel="noopener">{{ source.title }}</a></li>
          }
        </ul>
      </section>
    </div>
  `
})
export class ArticleContentComponent {
  readonly article = input.required<Article>();

  /** A link to "#id" alone would go to the home page. */
  readonly path = input.required<string>();

  protected readonly id = headingId;
  protected readonly sectionsBeforeAd = SECTIONS_BEFORE_AD;
}
