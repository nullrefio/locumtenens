import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import { AppRoutes } from './App'
import { AuthProvider } from './auth/auth'
import { ThemeProvider } from './lib/theme'
import { LookupProvider } from './lib/lookups'
import { JobActionsProvider } from './lib/jobActions'
import './index.css'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ThemeProvider>
      <BrowserRouter>
        <AuthProvider>
          <LookupProvider>
            <JobActionsProvider>
              <AppRoutes />
            </JobActionsProvider>
          </LookupProvider>
        </AuthProvider>
      </BrowserRouter>
    </ThemeProvider>
  </StrictMode>,
)
