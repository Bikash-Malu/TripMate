import { Outlet } from 'react-router-dom'
import { DocumentTitle } from '@/app/router/DocumentTitle'

/** Wraps every route so the browser tab always follows the current page. */
export function RootLayout() {
  return (
    <>
      <DocumentTitle />
      <Outlet />
    </>
  )
}
