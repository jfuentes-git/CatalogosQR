import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-admin-shell', standalone: true, imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './admin-shell.html', styleUrl: './admin-shell.css',
})
export class AdminShell { constructor(readonly auth: AuthService) {} }
