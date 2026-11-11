import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-shell', standalone: true, imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app-shell.html', styleUrl: './app-shell.css',
})
export class AppShell { constructor(readonly auth: AuthService) {} }
