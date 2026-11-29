import React from 'react';
import { createRoot } from 'react-dom/client';
import App from '../Shared/App';
import '../styles.css';
import '../Shared/styles.css';
import './styles.css';

createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <App role="admin" />
  </React.StrictMode>,
);
