"""Exercise direct confirmation email with TLS and unavailable SMTP."""
import argparse
import os
import socketserver
import ssl
import subprocess
import tempfile
import threading
from pathlib import Path

import run as qa


def main(test_deletion=False):
    env = qa.setup()
    if test_deletion:
        qa.migrate(env, "MakeGdprAttributionOptional")
    else:
        qa.migrate(env)
    qa.check("Fresh database has no email queue table", qa.count("sys.tables", "name='ExportDecisionEmails'") == 0)
    with qa.api(env) as (_, log):
        user, _, user_id, credentials = qa.account()
        admin, _ = qa.administrator()
        request_id = qa.submit(user)[1]["id"]
        result = qa.decide(admin, request_id)
        qa.check("SMTP failure reports unavailable after the approval is saved",
                 result[0] == 200 and result[1]["confirmationEmail"] == "unavailable" and
                 qa.count("ExportRequests", f"Id='{request_id}' AND Status='approved'") == 1)
        qa.check("SMTP failure is logged", b"An export decision email could not be sent" in os.pread(log.fileno(), 65536, 0))
        qa.check("SMTP failure does not make approval unusable", qa.download(user, request_id)[0] == 200)

    with tempfile.TemporaryDirectory() as directory:
        certificate = Path(directory) / "smtp.pem"
        key = Path(directory) / "key.pem"
        subprocess.run(["openssl","req","-x509","-newkey","rsa:2048","-nodes","-days","1",
             "-subj","/CN=127.0.0.1","-addext","subjectAltName=IP:127.0.0.1",
             "-keyout",str(key),"-out",str(certificate)],check=True,capture_output=True)
        tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        tls.load_cert_chain(certificate, key)
        received = []

        class Handler(socketserver.BaseRequestHandler):
            def handle(self):
                conn = self.request
                conn.settimeout(10)
                reader = conn.makefile("rb")
                conn.sendall(b"220 QA SMTP\r\n")
                encrypted = False
                recipient = None
                while line := reader.readline():
                    verb = line.split(maxsplit=1)[0].upper()
                    if verb == b"EHLO":
                        conn.sendall(b"250 QA SMTP\r\n" if encrypted else b"250-QA SMTP\r\n250 STARTTLS\r\n")
                    elif verb == b"STARTTLS":
                        conn.sendall(b"220 Ready\r\n")
                        reader.close()
                        conn = tls.wrap_socket(conn,server_side=True)
                        reader = conn.makefile("rb")
                        encrypted = True
                    elif verb == b"RCPT":
                        recipient = line.split(b":",1)[1].strip().strip(b"<>").decode()
                        conn.sendall(b"250 accepted\r\n")
                    elif verb == b"DATA":
                        conn.sendall(b"354 End with dot\r\n")
                        parts = []
                        while (part := reader.readline()) and part != b".\r\n":
                            parts.append(part)
                        received.append((recipient,b"".join(parts),encrypted))
                        conn.sendall(b"250 delivered\r\n")
                    elif verb == b"QUIT":
                        conn.sendall(b"221 goodbye\r\n")
                        break
                    else:
                        conn.sendall(b"250 OK\r\n")
                reader.close()
                conn.close()

        with socketserver.ThreadingTCPServer(("127.0.0.1",0),Handler) as service:
            thread = threading.Thread(target=service.serve_forever,daemon=True)
            thread.start()
            try:
                env.update(SSL_CERT_FILE=str(certificate), Email__SmtpHost="127.0.0.1",
                    Email__SmtpPort=str(service.server_address[1]),Email__FromAddress="privacy@example.invalid")
                with qa.api(env):
                    approved = qa.submit(user)[1]["id"]
                    decisions = qa.race(lambda: qa.decide(admin, approved), lambda: qa.decide(admin, approved))
                    successful = next(reply for reply in decisions if reply[0] == 200)
                    qa.check("Concurrent approval sends exactly one direct TLS email",
                        sorted(reply[0] for reply in decisions) == [200, 409] and
                        successful[1]["confirmationEmail"] == "sent" and len(received) == 1 and
                        received[0][2] and received[0][0] == credentials["email"] and b"approved" in received[0][1])
                    rejected = qa.submit(user)[1]["id"]
                    for request, action, status in ((rejected, "reject", "rejected"), (approved, "revoke", "revoked")):
                        before = len(received)
                        result = qa.decide(admin, request, action)
                        qa.check(f"{action.capitalize()} sends one generic TLS confirmation",
                            result[0] == 200 and result[1]["confirmationEmail"] == "sent" and
                            len(received) == before + 1 and received[-1][2] and
                            received[-1][0] == credentials["email"] and status.encode() in received[-1][1] and
                            b"attachment" not in received[-1][1] and user.encode() not in received[-1][1])
                    if test_deletion:
                        from gdpr import approved_deletion, delete_account

                        approval = approved_deletion(user, admin)
                        qa.check("GDPR deletion approval sends instructions and leaves the account intact",
                            qa.count("AspNetUsers", f"Id='{user_id}'") == 1 and len(received) == 4 and received[-1][2] and
                            received[-1][0] == credentials["email"] and b"account deletion request was approved" in received[-1][1] and
                            b"current password" in received[-1][1] and credentials["password"].encode() not in received[-1][1])
                        status, _, headers, _ = delete_account(user, credentials["password"], approval)
                        qa.check("GDPR sends its confirmation after the account is deleted",
                            status == 200 and headers.get("X-Privacy-Confirmation-Email") == "sent" and
                            qa.count("AspNetUsers", f"Id='{user_id}'") == 0 and len(received) == 5 and received[-1][2] and
                            received[-1][0] == credentials["email"] and b"Account deletion" in received[-1][1] and
                            credentials["password"].encode() not in received[-1][1] and user.encode() not in received[-1][1])
            finally:
                service.shutdown()
                thread.join()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--gdpr", action="store_true", help="Also check account deletion email on branches with GDPR.")
    main(test_deletion=parser.parse_args().gdpr)
