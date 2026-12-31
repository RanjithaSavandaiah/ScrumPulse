import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ConfirmationPopupComponent } from './core/components/confirmation-popup/confirmation-popup.component';
import { DemoBannerComponent } from './demo/demo-banner.component';
import { VoiceCaptureBarComponent } from './core/components/voice-capture-bar/voice-capture-bar.component';
import { ThemeService } from './core/services/theme.service';

@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    ConfirmationPopupComponent,
    DemoBannerComponent,
    VoiceCaptureBarComponent
  ],
  templateUrl: './app.component.html',
  styleUrl: './app.component.css'
})
export class AppComponent {
  constructor() {
    // Applies the theme on every page, also on those without the button for it.
    inject(ThemeService);
  }
}
