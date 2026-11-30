import { Component, ElementRef, EventEmitter, HostListener, Output, ViewChild, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { environment } from '../../environments/environment';
import { ApiService } from '../core/api.service';
import { PublicPlanSummary } from '../core/contracts';
import {
  HELP_ARTICLES,
  HelpArticle,
  HelpModuleCode,
  filterVisibleHelpArticles,
  hydrateHelpArticlesWithPlans,
  searchHelpArticles
} from './help-catalog';

export interface AssistantTopicOption {
  id: string;
  label: string;
  kind: 'steps' | 'rules' | 'faq' | 'missing';
  article: HelpArticle;
  stepHeading?: string;
  stepItems?: string[];
  faqQuestion?: string;
  faqAnswer?: string;
}

export interface AssistantMessage {
  id: number;
  sender: 'bot' | 'user';
  text: string;
  bullets?: string[];
  ordered?: boolean;
  route?: string;
  routeLabel?: string;
  menuChoices?: HelpArticle[];
  topicChoices?: AssistantTopicOption[];
  askResolved?: boolean;
  isAiAnswer?: boolean;
  resolvedDone?: boolean;
  showWhatsAppEscalation?: boolean;
}

export const SUPPORT_CHAT_STORAGE_KEY = 'catalogosqr.support-chat';

interface PersistedSupportChat {
  userEmail: string;
  nextId: number;
  messages: AssistantMessage[];
  selectedModuleId: string | null;
  lastTopicLabel: string;
  lastUserQuestion: string;
  userInput: string;
}

@Component({
  selector: 'app-support-assistant-widget',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './support-assistant-widget.html',
  styleUrl: './support-assistant-widget.css',
})
export class SupportAssistantWidget {
  @Output() closed = new EventEmitter<void>();
  @Output() minimized = new EventEmitter<void>();
  @ViewChild('drawerRef') drawerRef?: ElementRef<HTMLElement>;
  @ViewChild('messagesViewport') messagesViewport?: ElementRef<HTMLDivElement>;
  @ViewChild('composerInput') composerInput?: ElementRef<HTMLInputElement>;

  readonly messages = signal<AssistantMessage[]>([]);
  readonly selectedModule = signal<HelpArticle | null>(null);
  readonly lastTopicLabel = signal<string>('');
  readonly lastUserQuestion = signal<string>('');
  readonly thinking = signal(false);
  readonly plans = signal<PublicPlanSummary[]>([]);
  readonly dragPos = signal<{ left: number; top: number } | null>(null);
  readonly dragging = signal(false);
  userInput = '';

  private nextId = 1;
  private dragOffsetX = 0;
  private dragOffsetY = 0;
  private drawerWidth = 390;
  private drawerHeight = 580;

  constructor(readonly api: ApiService) {
    if (!this.restoreConversation()) {
      this.resetConversation();
    }
    this.api.publicPlans().then(list => this.plans.set(list)).catch(() => {});
  }

  readonly visibleArticles = computed<HelpArticle[]>(() => {
    const profile = this.api.currentProfile();
    const hydrated = hydrateHelpArticlesWithPlans(HELP_ARTICLES, this.plans());
    return filterVisibleHelpArticles(hydrated, {
      isAuthenticated: true,
      isOwner: this.api.isTenantOwner(),
      isPlatformAdmin: Boolean(profile?.isPlatformAdmin),
      hasModule: (code: HelpModuleCode) => this.canMemberSeeModule(code)
    });
  });

  readonly supportWhatsAppDigits = computed(() =>
    (environment.supportWhatsAppNumber || '').replace(/\D+/g, '')
  );

  readonly hasSupportWhatsApp = computed(() => this.supportWhatsAppDigits().length >= 8);

  readonly supportWhatsAppUrl = computed(() => {
    const digits = this.supportWhatsAppDigits();
    if (!digits) return '';
    const profile = this.api.currentProfile();
    const parts: string[] = ['Hola soporte técnico de CatálogosQR, necesito apoyo de un especialista.'];
    if (profile?.businessName) parts.push(`Negocio: ${profile.businessName}`);
    if (profile?.displayName || profile?.roleName) {
      parts.push(`Usuario: ${profile.displayName || profile.email} (${profile.isOwner ? 'Administrador' : profile.roleName || 'Miembro'})`);
    }
    const mod = this.selectedModule();
    if (mod) parts.push(`Menú consultado: ${mod.moduleLabel}`);
    if (this.lastTopicLabel()) parts.push(`Tema: ${this.lastTopicLabel()}`);
    if (this.lastUserQuestion()) parts.push(`Consulta: "${this.lastUserQuestion()}"`);
    return `https://wa.me/${digits}?text=${encodeURIComponent(parts.join('\n'))}`;
  });

  @HostListener('window:keydown.escape')
  onEscape(): void {
    this.minimize();
  }

  minimize(): void {
    this.persistConversation();
    this.minimized.emit();
  }

  closeDrawer(): void {
    this.persistConversation();
    this.closed.emit();
  }

  startDrag(event: PointerEvent): void {
    if ((event.target as HTMLElement)?.closest('button')) return;
    const el = this.drawerRef?.nativeElement;
    if (!el) return;
    const rect = el.getBoundingClientRect();
    this.drawerWidth = rect.width;
    this.drawerHeight = rect.height;
    this.dragOffsetX = event.clientX - rect.left;
    this.dragOffsetY = event.clientY - rect.top;
    this.dragPos.set({ left: rect.left, top: rect.top });
    this.dragging.set(true);
    event.preventDefault();
  }

  @HostListener('window:pointermove', ['$event'])
  onPointerMove(event: PointerEvent): void {
    if (!this.dragging()) return;
    const margin = 8;
    const maxLeft = Math.max(margin, window.innerWidth - this.drawerWidth - margin);
    const maxTop = Math.max(margin, window.innerHeight - this.drawerHeight - margin);
    const nextLeft = Math.min(maxLeft, Math.max(margin, event.clientX - this.dragOffsetX));
    const nextTop = Math.min(maxTop, Math.max(margin, event.clientY - this.dragOffsetY));
    this.dragPos.set({ left: nextLeft, top: nextTop });
  }

  @HostListener('window:pointerup')
  @HostListener('window:pointercancel')
  stopDrag(): void {
    if (this.dragging()) {
      this.dragging.set(false);
    }
  }

  resetConversation(): void {
    this.selectedModule.set(null);
    this.lastTopicLabel.set('');
    this.lastUserQuestion.set('');
    this.userInput = '';
    const name = this.api.currentProfile()?.displayName?.split(' ')[0];
    const greeting = name
      ? `¡Hola ${name}! Soy tu asistente de CatálogosQR. ¿Sobre qué menú necesitas ayuda hoy?`
      : '¡Hola! Soy tu asistente de CatálogosQR. ¿Sobre qué menú necesitas ayuda hoy?';

    this.messages.set([
      {
        id: this.nextId++,
        sender: 'bot',
        text: greeting,
        menuChoices: this.visibleArticles(),
      },
    ]);
    this.persistConversation();
    this.scrollToBottom();
  }

  selectMenu(article: HelpArticle): void {
    this.selectedModule.set(article);
    this.lastTopicLabel.set('');
    this.pushMessage({ sender: 'user', text: `Menú → ${article.moduleLabel}` });

    const topics: AssistantTopicOption[] = [];

    for (const group of article.steps) {
      topics.push({
        id: `step-${article.id}-${group.heading}`,
        label: group.heading,
        kind: 'steps',
        article,
        stepHeading: group.heading,
        stepItems: group.items,
      });
    }

    for (const faq of article.faqs) {
      topics.push({
        id: `faq-${article.id}-${faq.question}`,
        label: faq.question,
        kind: 'faq',
        article,
        faqQuestion: faq.question,
        faqAnswer: faq.answer,
      });
    }

    topics.push({
      id: `rules-${article.id}`,
      label: `Reglas principales de ${article.moduleLabel}`,
      kind: 'rules',
      article,
    });

    topics.push({
      id: `missing-${article.id}`,
      label: 'Mi tema no está en la lista',
      kind: 'missing',
      article,
    });

    this.pushMessage({
      sender: 'bot',
      text: `Estos son los temas disponibles en «${article.moduleLabel}». Selecciona uno o escribe tu duda abajo:`,
      topicChoices: topics,
    });
  }

  selectTopic(topic: AssistantTopicOption): void {
    this.pushMessage({ sender: 'user', text: topic.label });

    if (topic.kind === 'missing') {
      this.lastTopicLabel.set('Tema no listado');
      this.promptAiConsultation(
        `Entendido. Cuéntame con tus propias palabras qué necesitas sobre «${topic.article.moduleLabel}» y lo consultaré con nuestro asistente de IA.`
      );
      return;
    }

    this.lastTopicLabel.set(topic.label);

    if (topic.kind === 'steps' && topic.stepItems) {
      this.pushMessage({
        sender: 'bot',
        text: `${topic.stepHeading}:`,
        bullets: topic.stepItems,
        ordered: true,
        route: topic.article.route,
        routeLabel: topic.article.routeLabel,
        askResolved: true,
      });
      return;
    }

    if (topic.kind === 'faq' && topic.faqAnswer) {
      this.pushMessage({
        sender: 'bot',
        text: topic.faqAnswer,
        route: topic.article.route,
        routeLabel: topic.article.routeLabel,
        askResolved: true,
      });
      return;
    }

    this.pushMessage({
      sender: 'bot',
      text: `Reglas clave de «${topic.article.moduleLabel}»:`,
      bullets: topic.article.rules,
      ordered: false,
      route: topic.article.route,
      routeLabel: topic.article.routeLabel,
      askResolved: true,
    });
  }

  markResolved(messageId: number, resolved: boolean): void {
    const target = this.messages().find(m => m.id === messageId);
    const wasAiAnswer = !!target?.isAiAnswer;

    this.messages.update(list =>
      list.map(m => (m.id === messageId ? { ...m, askResolved: false, resolvedDone: true } : m))
    );

    if (resolved) {
      this.pushMessage({ sender: 'user', text: '✓ Sí, me ayudó' });
      this.pushMessage({
        sender: 'bot',
        text: '¡Qué gusto haberte ayudado! Que tengas un excelente día. Cuando necesites apoyo nuevamente, aquí estaré para atenderte.',
      });
    } else if (!wasAiAnswer) {
      this.pushMessage({ sender: 'user', text: '✕ No, necesito más ayuda' });
      this.promptAiConsultation(
        'De acuerdo. Escribe abajo tu duda o describe tu situación con tus propias palabras para consultarla con nuestro asistente de IA.'
      );
    } else {
      this.pushMessage({ sender: 'user', text: '✕ No, necesito más ayuda' });
      this.pushEscalationMessage(
        'Serás redirigido a WhatsApp para que uno de nuestros Agentes de Soporte te ayude a resolver tus dudas.'
      );
      const url = this.supportWhatsAppUrl();
      if (url) {
        setTimeout(() => {
          window.open(url, '_blank', 'noopener,noreferrer');
        }, 700);
      }
    }
  }

  async submitQuestion(): Promise<void> {
    const raw = this.userInput.trim();
    if (!raw || this.thinking()) return;
    this.userInput = '';
    this.lastUserQuestion.set(raw);
    this.pushMessage({ sender: 'user', text: raw });

    this.thinking.set(true);
    this.scrollToBottom();
    try {
      const rag = await this.api.askSupportAssistant(raw);
      const firstCitation = rag.citations?.[0];
      if (firstCitation) {
        const matchedArticle = this.visibleArticles().find(a => a.id === firstCitation.articleId) ?? null;
        if (matchedArticle) this.selectedModule.set(matchedArticle);
        this.lastTopicLabel.set(firstCitation.title);
      }

      this.pushMessage({
        sender: 'bot',
        text: rag.answer,
        route: firstCitation?.route ?? undefined,
        routeLabel: firstCitation?.moduleLabel ? `Ir a ${firstCitation.moduleLabel}` : undefined,
        isAiAnswer: true,
        askResolved: true,
        showWhatsAppEscalation: false,
      });
      return;
    } catch {
      // Si el backend de IA no está disponible, se resuelve con el buscador local.
      this.answerFromLocalCatalog(raw);
    } finally {
      this.thinking.set(false);
    }
  }

  private answerFromLocalCatalog(raw: string): void {
    const outcome = searchHelpArticles(this.visibleArticles(), raw);

    if (outcome.kind === 'exact' && outcome.results.length > 0) {
      const top = outcome.results[0];
      this.selectedModule.set(top.article);
      if (top.matchedFaqs.length > 0) {
        const faq = top.matchedFaqs[0];
        this.lastTopicLabel.set(faq.question);
        this.pushMessage({
          sender: 'bot',
          text: `${faq.question}\n\n${faq.answer}`,
          route: top.article.route,
          routeLabel: top.article.routeLabel,
          askResolved: true,
        });
      } else if (top.article.steps.length > 0) {
        const group = top.article.steps[0];
        this.lastTopicLabel.set(group.heading);
        this.pushMessage({
          sender: 'bot',
          text: `Encontré esto en «${top.article.moduleLabel}» — ${group.heading}:`,
          bullets: group.items,
          ordered: true,
          route: top.article.route,
          routeLabel: top.article.routeLabel,
          askResolved: true,
        });
      } else {
        this.pushMessage({
          sender: 'bot',
          text: top.article.summary,
          bullets: top.article.rules,
          route: top.article.route,
          routeLabel: top.article.routeLabel,
          askResolved: true,
        });
      }
      return;
    }

    if (outcome.kind === 'closest' && outcome.results.length > 0) {
      const suggestedTopics: AssistantTopicOption[] = outcome.results.map(r => ({
        id: `closest-${r.article.id}`,
        label: `${r.article.moduleLabel}: ${r.article.steps[0]?.heading || r.article.title}`,
        kind: r.article.steps.length ? 'steps' : 'rules',
        article: r.article,
        stepHeading: r.article.steps[0]?.heading,
        stepItems: r.article.steps[0]?.items,
      }));
      suggestedTopics.push({
        id: `closest-missing-${Date.now()}`,
        label: 'Ninguno de estos, hablar con soporte técnico',
        kind: 'missing',
        article: outcome.results[0].article,
      });

      this.pushMessage({
        sender: 'bot',
        text: 'No encontré una coincidencia exacta, pero esto es lo más cercano dentro de tus módulos habilitados:',
        topicChoices: suggestedTopics,
      });
      return;
    }

    this.pushEscalationMessage(
      `No encontré información sobre «${raw}» en la documentación disponible para tu perfil. Puedes escalar tu duda directamente con un especialista de soporte técnico por WhatsApp.`
    );
  }

  navigateAndClose(): void {
    this.minimize();
  }

  private promptAiConsultation(text: string): void {
    this.pushMessage({
      sender: 'bot',
      text,
    });
    setTimeout(() => this.composerInput?.nativeElement.focus(), 60);
  }

  private pushEscalationMessage(text: string): void {
    this.pushMessage({
      sender: 'bot',
      text,
      showWhatsAppEscalation: true,
    });
  }

  private pushMessage(partial: Omit<AssistantMessage, 'id'>): void {
    this.messages.update(list => [...list, { id: this.nextId++, ...partial }]);
    this.persistConversation();
    this.scrollToBottom();
  }

  private currentSessionEmail(): string {
    return (
      this.api.currentProfile()?.email ||
      sessionStorage.getItem('catalogosqr.user-email') ||
      localStorage.getItem('catalogosqr.user-email') ||
      ''
    ).trim().toLowerCase();
  }

  private persistConversation(): void {
    try {
      const payload: PersistedSupportChat = {
        userEmail: this.currentSessionEmail(),
        nextId: this.nextId,
        messages: this.messages(),
        selectedModuleId: this.selectedModule()?.id ?? null,
        lastTopicLabel: this.lastTopicLabel(),
        lastUserQuestion: this.lastUserQuestion(),
        userInput: this.userInput,
      };
      sessionStorage.setItem(SUPPORT_CHAT_STORAGE_KEY, JSON.stringify(payload));
    } catch {
      // Ignora cuotas de almacenamiento del navegador.
    }
  }

  private restoreConversation(): boolean {
    try {
      const raw = sessionStorage.getItem(SUPPORT_CHAT_STORAGE_KEY);
      if (!raw) return false;
      const saved = JSON.parse(raw) as PersistedSupportChat;
      const activeEmail = this.currentSessionEmail();
      if (saved.userEmail && activeEmail && saved.userEmail !== activeEmail) {
        sessionStorage.removeItem(SUPPORT_CHAT_STORAGE_KEY);
        return false;
      }
      if (!Array.isArray(saved.messages) || saved.messages.length === 0) return false;

      this.nextId = Math.max(saved.nextId || 1, ...saved.messages.map(m => m.id + 1));
      this.messages.set(saved.messages);
      if (saved.selectedModuleId) {
        const mod = this.visibleArticles().find(a => a.id === saved.selectedModuleId) ?? null;
        this.selectedModule.set(mod);
      }
      this.lastTopicLabel.set(saved.lastTopicLabel || '');
      this.lastUserQuestion.set(saved.lastUserQuestion || '');
      this.userInput = saved.userInput || '';
      this.scrollToBottom();
      return true;
    } catch {
      return false;
    }
  }

  private scrollToBottom(): void {
    setTimeout(() => {
      const el = this.messagesViewport?.nativeElement;
      if (el) el.scrollTop = el.scrollHeight;
    }, 30);
  }

  private canMemberSeeModule(code: HelpModuleCode): boolean {
    return this.api.hasModule(code);
  }
}
