import { CommonModule } from '@angular/common';
import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-validation-progress',
  imports: [CommonModule],
  templateUrl: './validation-progress.component.html',
})
export class ValidationProgressComponent {
  @Input() isValidating = false;
  @Input() progress = 0;
  @Input() message = 'Starting validation...';
}
