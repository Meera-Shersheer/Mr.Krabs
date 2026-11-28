"""Exercise durable approval confirmation across a failed send and API restart."""
import argparse
import socketserver
import ssl
import subprocess
import tempfile
import threading
import time
from pathlib import Path

import run as qa


def wait_for(predicate):
    for _ in range(40):
        if predicate():
            return True
        time.sleep(.5)
    return False


def main(test_deletion=False):
    env = qa.setup()
    qa.migrate(env)
    with qa.api(env):
        user, _, user_id, credentials = qa.account()
        admin, _ = qa.administrator()
        request_id = qa.submit(user)[1]["id"]
        result = qa.decide(admin, request_id)
        qa.check("Decision commits and queues mail before SMTP", result[0] == 200 and result[1]["confirmationEmail"] == "queued")
        qa.check("Failed SMTP attempt remains persisted for retry",
                 wait_for(lambda: qa.count("ExportDecisionEmails", f"RequestId='{request_id}' AND Attempts > 0") == 1))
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
                    qa.check("TLS SMTP receives the approval after API restart",
                        wait_for(lambda: bool(received)) and received[0][0] == credentials["email"] and
                        received[0][2] and b"approved" in received[0][1] and user.encode() not in received[0][1])
                    qa.check("Delivery removes its outbox row",
                        wait_for(lambda: qa.count("ExportDecisionEmails", f"RequestId='{request_id}'") == 0))
                    rejected = qa.submit(user)[1]["id"]
                    assert qa.decide(admin,rejected,"reject")[0] == 200
                    qa.check("Rejection also sends one generic TLS confirmation",
                        wait_for(lambda: len(received) >= 2) and received[1][0] == credentials["email"] and
                        b"rejected" in received[1][1] and b"attachment" not in received[1][1])
                    if test_deletion:
                        status, _, headers, _ = qa.request("/api/privacy/account", user,
                            {"confirm": True, "password": credentials["password"]}, method="DELETE")
                        qa.check("GDPR sends its confirmation after the account is deleted",
                            status == 200 and headers.get("X-Privacy-Confirmation-Email") == "sent" and
                            qa.count("AspNetUsers", f"Id='{user_id}'") == 0 and
                            wait_for(lambda: len(received) >= 3) and received[2][2] and
                            received[2][0] == credentials["email"] and b"Account deletion" in received[2][1] and
                            credentials["password"].encode() not in received[2][1] and user.encode() not in received[2][1])
            finally:
                service.shutdown()
                thread.join()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--gdpr", action="store_true", help="Also check account deletion email on branches with GDPR.")
    main(test_deletion=parser.parse_args().gdpr)
