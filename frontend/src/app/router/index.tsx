import { createBrowserRouter, Navigate, type RouteObject } from 'react-router-dom'
import { MainLayout } from '@/app/layouts/MainLayout'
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

export const routes: RouteObject[] = [
  {
    element: <PublicOnlyRoute />,
    children: [
      { path: 'login', element: <LoginPage /> },
      { path: 'register', element: <RegisterPage /> },
      { path: 'forgot-password', element: <ForgotPasswordPage /> },
    ],
  },
  { path: 'reset-password', element: <ResetPasswordPage /> },
  {
    element: <ProtectedRoute />,
    children: [
      {
        element: <MainLayout />,
        children: [
          { index: true, element: <Navigate to="/dashboard" replace /> },
          { path: 'dashboard', element: <DashboardPage /> },
          { path: 'planner', element: <PlannerPage /> },
          { path: 'trips/:tripId/itinerary', element: <ItineraryPage /> },
          { path: 'trips', element: <TripsPage /> },
          { path: 'trips/new', element: <TripFormPage /> },
          { path: 'trips/:tripId', element: <TripDetailPage /> },
          { path: 'trips/:tripId/expenses', element: <ExpensesPage /> },
          { path: 'trips/:tripId/budget', element: <BudgetPage /> },
          { path: 'trips/:tripId/documents', element: <DocumentsPage /> },
          { path: 'trips/:tripId/analytics', element: <AnalyticsPage /> },
          { path: 'trips/:tripId/assistant', element: <AssistantPage /> },
          { path: 'trips/:tripId/edit', element: <TripFormPage /> },
          { path: 'invitations/accept', element: <AcceptInvitationPage /> },
          { path: 'favorites', element: <FavoritesPage /> },
          { path: 'notifications', element: <NotificationsPage /> },
          { path: 'profile', element: <ProfilePage /> },
          { path: 'settings', element: <SettingsPage /> },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
]

export const createAppRouter = () => createBrowserRouter(routes)

