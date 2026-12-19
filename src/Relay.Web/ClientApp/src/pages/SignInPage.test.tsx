import { render, screen } from '@testing-library/react';
import { SignInPage } from './SignInPage';

describe('SignInPage', () => {
  it('renders the sign-in button', () => {
    render(<SignInPage />);

    expect(screen.getByRole('button', { name: /přihlásit se/i })).toBeInTheDocument();
  });
});
