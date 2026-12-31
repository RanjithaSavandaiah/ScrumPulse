export interface ArticleSection {
  heading: string;

  html: string;
}

export interface Article {
  keyPoints: string[];
  intro: string;
  sections: ArticleSection[];
  sources: { title: string; url: string }[];
}

export type Topic = 'Flow and queues' | 'Forecasting' | 'Metrics' | 'Scrum practice' | 'Code and quality' | 'Tools and data';

export interface ArticleSummary {
  slug: string;
  title: string;

  /** Also the meta description, so 160 characters at most. */
  summary: string;
  publishedOn: string;
  updatedOn?: string;
  readingMinutes: number;
  topic: Topic;
  load: () => Promise<Article>;
}

export function headingId(heading: string): string {
  return heading.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
}

export function countWords(article: Article): number {
  const text = [...article.keyPoints, article.intro, ...article.sections.flatMap(section => [section.heading, section.html])].join(' ');
  return text.replace(/<[^>]+>/g, ' ').split(/\s+/).filter(Boolean).length;
}
