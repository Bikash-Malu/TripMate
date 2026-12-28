import { createBrowserRouter, Navigate, type RouteObject } from 'react-router-dom'
import { MainLayout } from '@/app/layouts/MainLayout'
import { RootLayout } from '@/app/layouts/RootLayout'
import { ForgotPasswordPage } from '@/features/auth/ForgotPasswordPage'
import { LoginPage } from '@/features/auth/LoginPage'
import { RegisterPage } from '@/features/auth/RegisterPage'
import { ResetPasswordPage } from '@/features/auth/ResetPasswordPage'
import { ProtectedRoute, PublicOnlyRoute } from '@/features/auth/RouteGuards'
import { DashboardPage } from '@/features/dashboard/DashboardPage'
import { SettingsPage } from '@/features/settings/SettingsPage'
import { FavoritesPage } from '@/features/favorites/FavoritesPage'
import { NotificationsPage } from '@/features/notifications/NotificationsPage'
import { NotFoundPage } from '@/features/placeholder/NotFoundPage'
import { ItineraryPage } from '@/features/planner/ItineraryPage'
import { PlannerPage } from '@/features/planner/PlannerPage'
import { TripDetailPage } from '@/features/trips/TripDetailPage'
import { TripFormPage } from '@/features/trips/TripFormPage'
import { TripsPage } from '@/features/trips/TripsPage'
import { ExpensesPage } from '@/features/expenses/ExpensesPage'
import { DocumentsPage } from '@/features/documents/DocumentsPage'
import { AssistantPage } from '@/features/assistant/AssistantPage'
import { AnalyticsPage } from '@/features/insights/AnalyticsPage'
import { BudgetPage } from '@/features/finance/BudgetPage'
import { AcceptInvitationPage } from '@/features/members/AcceptInvitationPage'
import { ProfilePage } from '@/features/profile/ProfilePage'

const appRoutes: RouteObject[] = [
  {
    element: <PublicOnlyRoute />,
    children: [
      { path: 'login', element: <LoginPage />, handle: { title: 'Sign in' } },
      { path: 'register', element: <RegisterPage />, handle: { title: 'Create account' } },
      { path: 'forgot-password', element: <ForgotPasswordPage />, handle: { title: 'Forgot password' } },
    ],
  },
  { path: 'reset-password', element: <ResetPasswordPage />, handle: { title: 'Reset password' } },
  {
    element: <ProtectedRoute />,
    children: [
      {
        element: <MainLayout />,
        children: [
          { index: true, element: <Navigate to="/dashboard" replace /> },
          { path: 'dashboard', element: <DashboardPage />, handle: { title: 'Dashboard' } },
          { path: 'planner', element: <PlannerPage />, handle: { title: 'AI Trip Planner' } },
          { path: 'trips/:tripId/itinerary', element: <ItineraryPage />, handle: { title: 'Itinerary' } },
          { path: 'trips', element: <TripsPage />, handle: { title: 'My Trips' } },
          { path: 'trips/new', element: <TripFormPage />, handle: { title: 'New trip' } },
          { path: 'trips/:tripId', element: <TripDetailPage />, handle: { title: 'Trip details' } },
          { path: 'trips/:tripId/expenses', element: <ExpensesPage />, handle: { title: 'Expenses & settlement' } },
          { path: 'trips/:tripId/budget', element: <BudgetPage />, handle: { title: 'Budget & payments' } },
          { path: 'trips/:tripId/documents', element: <DocumentsPage />, handle: { title: 'Documents' } },
          { path: 'trips/:tripId/analytics', element: <AnalyticsPage />, handle: { title: 'Trip analytics' } },
          { path: 'trips/:tripId/assistant', element: <AssistantPage />, handle: { title: 'Trip assistant' } },
          { path: 'trips/:tripId/edit', element: <TripFormPage />, handle: { title: 'Edit trip' } },
          { path: 'invitations/accept', element: <AcceptInvitationPage />, handle: { title: 'Trip invitation' } },
          { path: 'favorites', element: <FavoritesPage />, handle: { title: 'Favorites' } },
          { path: 'notifications', element: <NotificationsPage />, handle: { title: 'Notifications' } },
          { path: 'profile', element: <ProfilePage />, handle: { title: 'Profile' } },
          { path: 'settings', element: <SettingsPage />, handle: { title: 'Settings' } },
          { path: '*', element: <NotFoundPage />, handle: { title: 'Page not found' } },
        ],
      },
    ],
  },
]

/** Every route sits under RootLayout, which keeps the browser tab title in step with the page. */
export const routes: RouteObject[] = [{ element: <RootLayout />, children: appRoutes }]

export const createAppRouter = () => createBrowserRouter(routes)

