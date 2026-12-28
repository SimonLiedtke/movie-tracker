import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth/auth.guard';

/** Every page requires a session, except the sign-in page. */
const protectedRoutes: Routes = [
  {
    path: 'movies',
    title: 'My movies · Movie Tracker',
    loadComponent: () => import('./features/movies/movie-list').then((m) => m.MovieList),
  },
  {
    path: 'movies/new',
    title: 'Add a movie manually · Movie Tracker',
    loadComponent: () => import('./features/movies/movie-form').then((m) => m.MovieForm),
  },
  {
    path: 'movies/:id',
    title: 'Movie · Movie Tracker',
    loadComponent: () => import('./features/movies/movie-detail').then((m) => m.MovieDetail),
  },
  {
    path: 'movies/:id/edit',
    title: 'Edit movie · Movie Tracker',
    loadComponent: () => import('./features/movies/movie-form').then((m) => m.MovieForm),
  },
  {
    path: 'diary',
    title: 'Diary · Movie Tracker',
    loadComponent: () => import('./features/diary/diary-list').then((m) => m.DiaryList),
  },
  {
    path: 'diary/new',
    title: 'Log a viewing · Movie Tracker',
    loadComponent: () => import('./features/diary/diary-entry-form').then((m) => m.DiaryEntryForm),
  },
  {
    path: 'diary/share',
    title: 'Share your diary · Movie Tracker',
    loadComponent: () => import('./features/diary/diary-share').then((m) => m.DiaryShare),
  },
  {
    path: 'diary/:id/edit',
    title: 'Edit diary entry · Movie Tracker',
    loadComponent: () => import('./features/diary/diary-entry-form').then((m) => m.DiaryEntryForm),
  },
  {
    path: 'watchlist',
    title: 'Watchlist · Movie Tracker',
    loadComponent: () => import('./features/watchlist/watchlist').then((m) => m.Watchlist),
  },
  {
    path: 'statistics',
    title: 'Statistics · Movie Tracker',
    loadComponent: () => import('./features/statistics/statistics').then((m) => m.Statistics),
  },
  {
    path: 'activity',
    title: 'Activity log · Movie Tracker',
    loadComponent: () => import('./features/activity/activity-log').then((m) => m.ActivityLog),
  },
  {
    path: 'import',
    title: 'Import from Letterboxd · Movie Tracker',
    loadComponent: () =>
      import('./features/import/letterboxd-import').then((m) => m.LetterboxdImport),
  },
];

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: 'Sign in · Movie Tracker',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/login/login').then((m) => m.Login),
  },
  {
    // A share link needs no session: whoever has it reads that diary, and nothing else.
    path: 'shared/diary/:token',
    title: 'Shared diary · Movie Tracker',
    loadComponent: () => import('./features/shared-diary/shared-diary').then((m) => m.SharedDiary),
  },
  { path: '', canActivateChild: [authGuard], children: protectedRoutes },
  { path: '**', redirectTo: '' },
];
