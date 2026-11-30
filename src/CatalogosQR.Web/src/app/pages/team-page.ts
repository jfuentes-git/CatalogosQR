import { Component, computed, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import {
  ProblemDetails,
  TeamMemberSummary,
  TeamOverviewResponse,
  TenantInvitationResult,
  TenantRoleSummary
} from '../core/contracts';

interface RoleDraft {
  name: string;
  modules: Record<string, boolean>;
}

@Component({
  selector: 'app-team-page',
  standalone: true,
  imports: [FormsModule, DatePipe, RouterLink],
  templateUrl: './team-page.html',
  styleUrl: './team-page.css'
})
export class TeamPage implements OnInit {
  readonly activeTab = signal<'members' | 'roles'>('members');
  readonly overview = signal<TeamOverviewResponse | null>(null);
  readonly roles = signal<TenantRoleSummary[]>([]);
  readonly loading = signal(true);

  readonly invitation = signal<TenantInvitationResult | null>(null);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly message = signal('');

  // Invite form
  email = '';
  inviteRoleId = '';

  // Filters
  readonly searchTerm = signal('');
  readonly roleFilter = signal('ALL');
  readonly statusFilter = signal<'ALL' | 'ACTIVE' | 'INACTIVE'>('ALL');

  // Inline jobTitle editing
  readonly editingJobTitleUserId = signal<string | null>(null);
  editingJobTitleValue = '';

  // Modals
  readonly alertModal = signal<{ title: string; message: string; showUpgradeLink?: boolean } | null>(null);
  readonly transferCandidate = signal<TeamMemberSummary | null>(null);
  readonly transferring = signal(false);

  // Roles tab state
  readonly showNewRoleForm = signal(false);
  newRoleName = '';
  newRoleModules: Record<string, boolean> = {
    CATALOGS: true,
    ORDERS: true,
    INVENTORY: false,
    CASHIER: false,
    DASHBOARD: false,
    CUSTOMERS: true
  };
  readonly roleDrafts = signal<Record<string, RoleDraft>>({});
  readonly roleBusyId = signal<string | null>(null);
  readonly roleMessage = signal('');
  readonly roleError = signal('');

  readonly moduleOptions = [
    { code: 'CATALOGS', label: 'Catálogos' },
    { code: 'ORDERS', label: 'Pedidos' },
    { code: 'CUSTOMERS', label: 'Clientes' },
    { code: 'INVENTORY', label: 'Inventario' },
    { code: 'CASHIER', label: 'Caja' },
    { code: 'DASHBOARD', label: 'Dashboard BI' }
  ];

  readonly assignableRoles = computed(() => this.roles().filter(r => !r.isOwner));

  readonly filteredMembers = computed(() => {
    const members = this.overview()?.members ?? [];
    const term = this.searchTerm().trim().toLowerCase();
    const roleId = this.roleFilter();
    const status = this.statusFilter();

    return members.filter(m => {
      if (roleId !== 'ALL' && m.roleId !== roleId) return false;
      if (status === 'ACTIVE' && !m.isActive) return false;
      if (status === 'INACTIVE' && m.isActive) return false;
      if (term) {
        const hay = `${m.displayName} ${m.email} ${m.jobTitle ?? ''} ${m.roleName}`.toLowerCase();
        if (!hay.includes(term)) return false;
      }
      return true;
    });
  });

  readonly seatsUsagePercent = computed(() => {
    const seats = this.overview()?.seats;
    if (!seats || seats.userLimit <= 0) return 0;
    return Math.min(100, Math.round((seats.occupiedSeats / seats.userLimit) * 100));
  });

  constructor(private api: ApiService, private router: Router) {}

  async ngOnInit(): Promise<void> {
    await this.loadAll();
  }

  async loadAll(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      const [overview, roles] = await Promise.all([
        this.api.teamOverview(),
        this.api.teamRoles()
      ]);
      this.overview.set(overview);
      this.roles.set(roles);
      this.syncRoleDrafts(roles);
      if (!this.inviteRoleId) {
        const general = roles.find(r => r.isGeneral);
        if (general) this.inviteRoleId = general.roleId;
      }
    } catch (error: unknown) {
      this.error.set(this.extractError(error, 'No se pudo cargar la información del equipo.'));
    } finally {
      this.loading.set(false);
    }
  }

  private syncRoleDrafts(roles: TenantRoleSummary[]): void {
    const drafts: Record<string, RoleDraft> = {};
    for (const r of roles) {
      if (r.isSystem) continue;
      drafts[r.roleId] = {
        name: r.name,
        modules: {
          CATALOGS: r.moduleCodes.includes('CATALOGS'),
          ORDERS: r.moduleCodes.includes('ORDERS'),
          INVENTORY: r.moduleCodes.includes('INVENTORY'),
          CASHIER: r.moduleCodes.includes('CASHIER'),
          DASHBOARD: r.moduleCodes.includes('DASHBOARD')
        }
      };
    }
    this.roleDrafts.set(drafts);
  }

  clearFilters(): void {
    this.searchTerm.set('');
    this.roleFilter.set('ALL');
    this.statusFilter.set('ALL');
  }

  hasActiveFilters(): boolean {
    return this.searchTerm().trim() !== '' || this.roleFilter() !== 'ALL' || this.statusFilter() !== 'ALL';
  }

  async createInvitation(): Promise<void> {
    if (!this.email.trim()) return;
    const seats = this.overview()?.seats;
    if (seats && seats.userLimit >= 0 && seats.occupiedSeats >= seats.userLimit) {
      this.alertModal.set({
        title: 'Límite de usuarios alcanzado',
        message: `Tu plan ${seats.planName} permite hasta ${seats.userLimit} usuario(s) y actualmente tienes ${seats.occupiedSeats} ocupado(s) (incluyendo invitaciones pendientes). Sube de plan para agregar más miembros.`,
        showUpgradeLink: true
      });
      return;
    }

    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.invitation.set(null);
    try {
      const result = await this.api.createTenantInvitation(this.email.trim(), this.inviteRoleId || null);
      this.invitation.set(result);
      this.email = '';
      await this.loadAll();
    } catch (error: unknown) {
      const msg = this.extractError(error, 'No se pudo crear la invitación.');
      if (msg.toLowerCase().includes('plan') && msg.toLowerCase().includes('permite')) {
        this.alertModal.set({
          title: 'Límite de usuarios alcanzado',
          message: msg,
          showUpgradeLink: true
        });
      } else {
        this.error.set(msg);
      }
    } finally {
      this.busy.set(false);
    }
  }

  inviteUrl(): string {
    const token = this.invitation()?.token;
    return token ? `${globalThis.location.origin}/accept-invitation?token=${encodeURIComponent(token)}` : '';
  }

  async copyInviteUrl(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.inviteUrl());
      this.message.set('Enlace copiado. Compártelo directamente con la persona invitada.');
    } catch {
      this.message.set('Copia el enlace del campo y compártelo directamente con la persona invitada.');
    }
  }

  async toggleMemberActive(member: TeamMemberSummary, event: Event): Promise<void> {
    const checkbox = event.target as HTMLInputElement;
    const desiredState = checkbox.checked;

    if (member.isOwner && !desiredState) {
      checkbox.checked = true;
      this.alertModal.set({
        title: 'No se puede desactivar al Administrador',
        message: 'Primero debes transferir la administración a otro miembro activo antes de poder desactivar esta cuenta.',
        showUpgradeLink: false
      });
      return;
    }

    const seats = this.overview()?.seats;
    if (desiredState && !member.isActive && seats && seats.userLimit >= 0 && seats.occupiedSeats >= seats.userLimit) {
      checkbox.checked = false;
      this.alertModal.set({
        title: 'Límite de usuarios alcanzado',
        message: `Tu plan ${seats.planName} permite ${seats.userLimit} usuario(s) y no quedan asientos disponibles. Desactiva otro usuario, cancela una invitación pendiente o sube de plan para reactivar esta cuenta.`,
        showUpgradeLink: true
      });
      return;
    }

    this.error.set('');
    this.message.set('');
    try {
      await this.api.setTeamMemberActive(member.userId, desiredState);
      this.message.set(desiredState ? `${member.displayName} fue reactivado.` : `${member.displayName} fue desactivado.`);
      await this.loadAll();
    } catch (error: unknown) {
      checkbox.checked = member.isActive;
      const msg = this.extractError(error, 'No se pudo actualizar el estado del usuario.');
      if (msg.toLowerCase().includes('plan') && msg.toLowerCase().includes('permite')) {
        this.alertModal.set({ title: 'Límite de usuarios alcanzado', message: msg, showUpgradeLink: true });
      } else {
        this.alertModal.set({ title: 'Acción no permitida', message: msg, showUpgradeLink: false });
      }
    }
  }

  async changeMemberRole(member: TeamMemberSummary, roleId: string): Promise<void> {
    if (!roleId || roleId === member.roleId) return;
    this.error.set('');
    this.message.set('');
    try {
      await this.api.assignTeamMemberRole(member.userId, roleId);
      this.message.set(`Se actualizó el rol de ${member.displayName}.`);
      await this.loadAll();
    } catch (error: unknown) {
      this.error.set(this.extractError(error, 'No se pudo cambiar el rol del miembro.'));
      await this.loadAll();
    }
  }

  startEditJobTitle(member: TeamMemberSummary): void {
    this.editingJobTitleUserId.set(member.userId);
    this.editingJobTitleValue = member.jobTitle ?? '';
  }

  cancelEditJobTitle(): void {
    this.editingJobTitleUserId.set(null);
    this.editingJobTitleValue = '';
  }

  async saveJobTitle(member: TeamMemberSummary): Promise<void> {
    this.error.set('');
    try {
      await this.api.updateTeamMemberJobTitle(member.userId, this.editingJobTitleValue.trim() || null);
      this.editingJobTitleUserId.set(null);
      this.message.set(`Puesto actualizado para ${member.displayName}.`);
      await this.loadAll();
    } catch (error: unknown) {
      this.error.set(this.extractError(error, 'No se pudo actualizar el puesto.'));
    }
  }

  openTransferModal(member: TeamMemberSummary): void {
    this.transferCandidate.set(member);
  }

  async confirmTransferOwnership(): Promise<void> {
    const candidate = this.transferCandidate();
    if (!candidate) return;
    this.transferring.set(true);
    this.error.set('');
    try {
      await this.api.transferTeamOwnership(candidate.userId);
      this.transferCandidate.set(null);
      await this.api.refreshProfile();
      await this.router.navigateByUrl(this.api.firstAllowedRoute());
    } catch (error: unknown) {
      this.transferCandidate.set(null);
      this.alertModal.set({
        title: 'No se pudo transferir la administración',
        message: this.extractError(error, 'Ocurrió un error al transferir la administración.'),
        showUpgradeLink: false
      });
    } finally {
      this.transferring.set(false);
    }
  }

  async revokeInvitation(invitationId: string): Promise<void> {
    this.error.set('');
    this.message.set('');
    try {
      await this.api.revokeTeamInvitation(invitationId);
      this.message.set('Invitación cancelada. El asiento quedó disponible.');
      await this.loadAll();
    } catch (error: unknown) {
      this.error.set(this.extractError(error, 'No se pudo cancelar la invitación.'));
    }
  }

  // Roles management
  async createRole(): Promise<void> {
    if (!this.newRoleName.trim()) return;
    this.roleBusyId.set('NEW');
    this.roleError.set('');
    this.roleMessage.set('');
    try {
      const selectedModules = this.moduleOptions
        .filter(m => this.newRoleModules[m.code])
        .map(m => m.code);
      await this.api.createTeamRole({
        name: this.newRoleName.trim(),
        moduleCodes: selectedModules
      });
      this.newRoleName = '';
      this.newRoleModules = { CATALOGS: true, ORDERS: true, INVENTORY: false, CASHIER: false };
      this.showNewRoleForm.set(false);
      this.roleMessage.set('Rol creado correctamente.');
      await this.loadAll();
    } catch (error: unknown) {
      this.roleError.set(this.extractError(error, 'No se pudo crear el rol.'));
    } finally {
      this.roleBusyId.set(null);
    }
  }

  async saveRole(role: TenantRoleSummary): Promise<void> {
    const draft = this.roleDrafts()[role.roleId];
    if (!draft || !draft.name.trim()) return;
    this.roleBusyId.set(role.roleId);
    this.roleError.set('');
    this.roleMessage.set('');
    try {
      const selectedModules = this.moduleOptions
        .filter(m => draft.modules[m.code])
        .map(m => m.code);
      await this.api.updateTeamRole(role.roleId, {
        name: draft.name.trim(),
        moduleCodes: selectedModules
      });
      this.roleMessage.set(`Permisos del rol "${draft.name.trim()}" guardados.`);
      await this.loadAll();
    } catch (error: unknown) {
      this.roleError.set(this.extractError(error, 'No se pudo actualizar el rol.'));
    } finally {
      this.roleBusyId.set(null);
    }
  }

  async deleteRole(role: TenantRoleSummary): Promise<void> {
    this.roleBusyId.set(role.roleId);
    this.roleError.set('');
    this.roleMessage.set('');
    try {
      await this.api.deleteTeamRole(role.roleId);
      this.roleMessage.set(`Rol "${role.name}" eliminado.`);
      await this.loadAll();
    } catch (error: unknown) {
      this.roleError.set(this.extractError(error, 'No se pudo eliminar el rol.'));
    } finally {
      this.roleBusyId.set(null);
    }
  }

  async seedSuggestedRoles(): Promise<void> {
    this.roleBusyId.set('SUGGESTED');
    this.roleError.set('');
    this.roleMessage.set('');
    try {
      await this.api.seedSuggestedTeamRoles();
      this.roleMessage.set('Se agregaron los roles sugeridos (Cajero, Cocinero, Mesero, Control, Almacén).');
      await this.loadAll();
    } catch (error: unknown) {
      this.roleError.set(this.extractError(error, 'No se pudieron crear los roles sugeridos.'));
    } finally {
      this.roleBusyId.set(null);
    }
  }

  closeAlertModal(): void {
    this.alertModal.set(null);
  }

  private extractError(error: unknown, fallback: string): string {
    const body = (error as { error?: ProblemDetails })?.error;
    const messages = Object.values(body?.errors ?? {}).flat();
    return messages.join(' ') || body?.detail || body?.title || fallback;
  }
}
