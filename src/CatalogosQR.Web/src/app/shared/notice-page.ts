import { Component, Input } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-notice-page',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './notice-page.html', styleUrl: './notice-page.css',
})
export class NoticePage {
  @Input() title = 'En preparación';
  @Input() description = 'Esta área está planeada para CatálogosQR.';
}
