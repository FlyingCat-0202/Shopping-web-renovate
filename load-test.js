import http from 'k6/http';
import { check } from 'k6';

export const options = {
  stages: [
    { duration: '15s', target: 100 },
    { duration: '25s', target: 300 },
    { duration: '25s', target: 600 },
    { duration: '15s', target: 0 },
  ],
  thresholds: {
    http_req_failed: ['rate<0.05'],
    http_req_duration: ['p(95)<500'],
  },
};

const BASE_URL = __ENV.BASE_URL || 'https://localhost:7014';

export default function () {
  const page = Math.floor(Math.random() * 50) + 1;
  const res = http.get(`${BASE_URL}/api/product?pageNumber=${page}`);
  check(res, { 'status is 200': (r) => r.status === 200 });
}
