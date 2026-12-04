import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import { QueryClientProvider } from '@tanstack/react-query'

import './styles/fonts.css'
import '@po-ui/style/css/po-theme-default-variables.min.css'
import './styles/tokens.css'
import './styles/base.css'
import './styles/portal.css'
import './styles/app.css'
import './styles/utilities.css'
import './styles/configuracao.css'
import './styles/settings.css'
import './styles/personal-settings.css'
import './styles/pfboot.css'
import './styles/llm-setup.css'
import './styles/llm-module.css'

import { queryClient } from './lib/queryClient'
import { AuthProvider } from './lib/auth'
import { FeedbackProvider } from './components/feedback/Feedback'
import App from './App.tsx'
import './styles/poui.css'
import './styles/po-components.css'
import './styles/po-theme.css'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <AuthProvider>
          <FeedbackProvider>
            <App />
          </FeedbackProvider>
        </AuthProvider>
      </BrowserRouter>
    </QueryClientProvider>
  </StrictMode>,
)
