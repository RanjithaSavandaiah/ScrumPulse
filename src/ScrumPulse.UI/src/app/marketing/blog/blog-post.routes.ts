import { Routes } from '@angular/router';
import { BlogPostComponent, articleResolver } from './blog-post.component';

export const routes: Routes = [{ path: '', component: BlogPostComponent, resolve: { article: articleResolver } }];
