import { HttpInterceptorFn } from '@angular/common/http';
import { demoInterceptor } from '../../demo/demo.interceptor';
import { errorInterceptor } from './error.interceptor';
import { sessionCredentialsInterceptor } from './session-credentials.interceptor';

/** The error interceptor comes first, so it also handles what demo mode refuses. */
export const apiInterceptors: HttpInterceptorFn[] = [errorInterceptor, demoInterceptor, sessionCredentialsInterceptor];
