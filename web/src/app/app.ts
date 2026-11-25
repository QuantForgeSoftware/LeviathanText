import { Component, signal } from '@angular/core';
import { ProjectsPage } from './projects-page';
import { RenderingCheck } from './rendering-check';
import { JobsPanel } from './jobs-panel';
import { AuthPanel } from './auth-panel';
import { OfflineBanner } from './offline-banner';
import { RunsPanel } from './runs-panel';
import { UsersPanel } from './users-panel';
import { AuditPanel } from './audit-panel';
import { InviteAcceptPanel } from './invite-accept-panel';

@Component({
  selector: 'app-root',
  imports: [ProjectsPage, RenderingCheck, JobsPanel, AuthPanel, OfflineBanner, RunsPanel, UsersPanel, AuditPanel, InviteAcceptPanel],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {
  protected readonly title = signal('LeviathanText');

  protected followHelpLink(event: MouseEvent): void {
    // Fragment-only hrefs resolve against /ui/ under the Angular base tag. Scroll
    // without navigating so an open project's query and mounted drafts stay intact.
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const anchor = event.target instanceof Element ? event.target.closest('a[href^="#"]') : null;
    const id = anchor?.getAttribute('href')?.slice(1);
    if (!id) return;
    const section = document.getElementById(id);
    if (!section) return;
    event.preventDefault();
    section.scrollIntoView({ block: 'start' });
  }

}
