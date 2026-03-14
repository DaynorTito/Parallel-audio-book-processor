import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { ToastComponent } from './shared/components/toast/toast.component';
import { AudioUploadComponent } from './features/audio/components/audio-upload/audio-upload.component';
import { AudioListComponent } from './features/audio/components/audio-list/audio-list.component';

@Component({
  selector: 'app-root',
  imports: [
    CommonModule,
    AudioUploadComponent,
    AudioListComponent,
    ToastComponent
  ],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss'
})
export class AppComponent {
  title = 'audio-processor-client';
}
