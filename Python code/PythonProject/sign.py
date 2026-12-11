import base64
import TBS
import hashlib

# 这个函数需要用一个按钮调用，按钮就叫“生成数字签名”
def get_sign():
    # 获取RSA私钥部分操作
    private_key, public_key = TBS.get_ras_key()
    private_number = private_key.private_numbers()
    n = private_number.public_numbers.n
    d = private_number.d

    data = TBS.get_der_data(public_key)
    padde_data = TBS.padding(data)
    b = TBS.split_into_blocks(padde_data)
    my_hash = TBS.get_final_hash(b)

    std_hash = hashlib.sha256(data).digest()

    my_hash_bytes = b''.join(word.to_bytes(4, 'big') for word in my_hash)

    padded_sign = TBS.pkcs1_v1_5_pad_for_signing(my_hash_bytes)
    ori_sign = TBS.rsa_sign(padded_sign, n, d)

    cert_der = TBS.get_cert_der(data, ori_sign)

    b64 = base64.b64encode(cert_der).decode('ascii')
    pem = "-----BEGIN CERTIFICATE-----\n"
    pem += "\n".join(b64[i:i + 64] for i in range(0, len(b64), 64))
    pem += "\n-----END CERTIFICATE-----\n"

    with open('cert.pem', 'w') as f:
        f.write(pem)
    return pem, std_hash.hex(), my_hash_bytes.hex()