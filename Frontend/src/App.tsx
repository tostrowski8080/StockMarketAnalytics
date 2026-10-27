import { useEffect, useState } from 'react';
import axios from 'axios';
import * as signalR from '@microsoft/signalr';
import 'bootstrap/dist/css/bootstrap.min.css';

interface HealthResponse {
  status: string;
  service: string;
  serverTimeUtc: string;
}

export default function App() {
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [wsMessage, setWsMessage] = useState<string>('Łączenie z SignalR Hub...');

  useEffect(() => {
    axios.get<HealthResponse>('/api/health')
      .then(res => setHealth(res.data))
      .catch(err => console.error('Błąd połączenia z API:', err));

    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/market')
      .withAutomaticReconnect()
      .build();

    connection.on('Connected', (data: { message: string; timestamp: string }) => {
      setWsMessage(`${data.message} (${new Date(data.timestamp).toLocaleTimeString()})`);
    });

    connection.start()
      .catch(err => setWsMessage(`Błąd SignalR: ${err.message}`));

    return () => {
      connection.stop();
    };
  }, []);

  return (
    <div className="bg-dark text-light min-vh-100 py-5">
      <div className="container">
        <h1 className="mb-4">Stock Market Analytics – Centrum Analityczne</h1>
        <div className="card bg-secondary text-white mb-3">
          <div className="card-body">
            <h5 className="card-title">Status połączenia z Backendem (.NET 10 LTS)</h5>
            <p className="mb-1">
              <strong>REST API (/api/health):</strong>{' '}
              {health ? `${health.status} – ${health.service}` : 'Sprawdzanie...'}
            </p>
            <p className="mb-0">
              <strong>SignalR WebSocket (/hubs/market):</strong> {wsMessage}
            </p>
          </div>
        </div>
      </div>
    </div>
  );
}