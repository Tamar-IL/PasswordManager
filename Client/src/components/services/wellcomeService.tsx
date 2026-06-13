import axios from 'axios';
import { API_URL } from '../../config';

export const Login = async () => {
  const response = await axios.get(`${API_URL}users`);
  return response.data;
};
export const Register = async () => {
  const response = await axios.post(`${API_URL}users`);
  return response.data;
};


