import { Component, Input, OnChanges, SimpleChanges, inject, signal } from '@angular/core';
import { TranslocoPipe } from '@ngneat/transloco';
import { MenuItem, MenuItemCommandEvent } from 'primeng/api';
import { DrawerModule } from 'primeng/drawer';
import { PanelMenuModule } from 'primeng/panelmenu';

import { ShellMenuService } from './shell-menu.service';

@Component({
  selector: 'app-mobile-nav',
  standalone: true,
  imports: [DrawerModule, PanelMenuModule, TranslocoPipe],
  templateUrl: './mobile-nav.component.html',
  styleUrl: './mobile-nav.component.scss',
})
export class MobileNavComponent implements OnChanges {
  private readonly menuService = inject(ShellMenuService);

  @Input() menuItems: MenuItem[] = [];

  readonly isDrawerVisible = signal(false);
  readonly panelMenuPt = this.menuService.panelMenuPt;
  drawerMenuItems: MenuItem[] = [];

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['menuItems']) {
      this.drawerMenuItems = this.wrapMenuItems(this.menuItems);
    }
  }

  onToggleMobileMenu(): void {
    this.isDrawerVisible.update((open) => !open);
  }

  onDrawerVisibleChange(visible: boolean): void {
    this.isDrawerVisible.set(visible);
  }

  private wrapMenuItems(items: MenuItem[]): MenuItem[] {
    return items.map((item) => {
      const childItems = item.items?.length ? this.wrapMenuItems(item.items) : undefined;
      const hasChildren = !!childItems?.length;

      return {
        ...item,
        items: childItems,
        command: hasChildren ? item.command : this.wrapLeafCommand(item.command),
      };
    });
  }

  private wrapLeafCommand(original?: MenuItem['command']): MenuItem['command'] {
    if (!original) {
      return () => this.isDrawerVisible.set(false);
    }

    return (event: MenuItemCommandEvent) => {
      original(event);
      this.isDrawerVisible.set(false);
    };
  }
}
