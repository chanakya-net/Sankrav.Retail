import type { SegmentedFilterOption } from '../../../shared/components/search-segmented-filter-bar/search-segmented-filter-bar.component';

export type UserRoleFilter = 'all' | 'owner' | 'manager' | 'staff';

export const USER_ROLE_FILTER_OPTIONS: readonly SegmentedFilterOption<UserRoleFilter>[] = [
  { label: 'common.all', value: 'all' },
  { label: 'users.owner', value: 'owner' },
  { label: 'users.manager', value: 'manager' },
  { label: 'users.staff', value: 'staff' },
];
