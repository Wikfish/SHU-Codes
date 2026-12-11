from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import rsa
from cryptography.hazmat.backends import default_backend
from asn1crypto import x509, core, pem, keys, algos
import datetime

def get_ras_key():
    private_key = rsa.generate_private_key(
        public_exponent=65537,
        key_size=2048,
        backend=default_backend()
    )
    public_key = private_key.public_key()
    return private_key, public_key
# 生成预先设置好的TBSCertificate并且经过ASN.1算法进行der编码
# 返回der_data用于下一步的计算哈希值
def get_der_data(public_key):
    # 将公钥转换为asn1crypto能识别的SubjectPublicKeyInfo格式
    # 先序列化为DER格式的公钥（SubjectPublicKeyInfo结构）
    pub_spki_der = public_key.public_bytes(
        encoding=serialization.Encoding.DER,
        format=serialization.PublicFormat.SubjectPublicKeyInfo
    )
    # 使用asn1crypto加载
    spki = keys.PublicKeyInfo.load(pub_spki_der)

    # 2. 构建TBSCertificate的各字段
    # 版本: v3 (值为2, 因为版本从v1(0)开始计数)
    version = x509.Version(2)  # v3

    # 序列号: 随机正整数（建议不超过20字节）
    serial_number = core.Integer(1234567890)

    # 签名算法: sha256WithRSAEncryption (OID 1.2.840.113549.1.1.11)
    signature_algo = algos.SignedDigestAlgorithm({
        'algorithm': algos.SignedDigestAlgorithmId('sha256_rsa'),
        'parameters': core.Null()
    })
    # 颁发者: 这里使用一个简单的DN (Distinguished Name)
    issuer = x509.Name.build({
        'common_name': 'Example CA',
        'country_name': 'CN',
        'organization_name': 'Example Org'
    })

    # 有效期: 从当前时间到一年后
    current_time = datetime.datetime.now(datetime.timezone.utc)
    not_before = x509.UTCTime(current_time)
    not_after = x509.UTCTime(current_time + datetime.timedelta(days=365))
    validity = x509.Validity({
        'not_before': not_before,
        'not_after': not_after
    })

    # 主体: 这里与颁发者相同（自签名）
    subject = x509.Name.build({
        'common_name': 'Example CA',
        'country_name': 'CN',
        'organization_name': 'Example Org'
    })

    # 主体公钥信息: 使用前面加载的spki
    subject_public_key_info = spki

    # 3. 构建TBSCertificate对象
    tbscert = x509.TbsCertificate({
        'version': version,
        'serial_number': serial_number,
        'signature': signature_algo,
        'issuer': issuer,
        'validity': validity,
        'subject': subject,
        'subject_public_key_info': subject_public_key_info,
    })

    # 4. 编码为DER二进制
    der_data = tbscert.dump()

    return der_data
    # 5. 输出DER的十六进制形式（前200字节，便于观察）
    print("DER编码（十六进制，前200字节）：")
    hex_str = der_data.hex()
    print(hex_str[:400])  # 每字节两个字符，200字节就是400个字符

# 用于填充der_data的函数，返回的值
def padding(der:bytes)->bytes:
    # 计算比特长度
    L = len(der)
    bit_len = L * 8

    # 追加0x80
    padded_data = der + b'\x80'

    # 计算需要填充多少个0x00
    # 实际上是(L + 1 + k) % 64 == 56
    # 信息长度+一个0x80+k个0x00 的结果%64后为56，留8个字节用于存储之前计算的bit_len
    k = (56 - (L + 1) % 64) % 64

    # 追加k个0x00
    padded_data += b'\x00' * k

    # 追加原始bit长度，按大端序
    padded_data += bit_len.to_bytes(8, 'big')

    return padded_data

# 对padded_data进行分块，返回的是存储列表的列表
# blocks列表 存储 words列表
# words列表 存储 16个32位的整数
# 将填充后的消息分割成64字节的块，每个块拆成16个32位大端字
def split_into_blocks(padded: bytes):
    if len(padded) % 64 != 0:
        raise ValueError("Padded data length must be a multiple of 64")
    blocks = []
    for i in range(0, len(padded), 64):
        block_bytes = padded[i:i + 64]
        # 拆成16个32位大端字
        words = []
        for j in range(0, 64, 4):
            word_bytes = block_bytes[j:j + 4]
            word = int.from_bytes(word_bytes, 'big')  # 按大端序转换成整数
            words.append(word)
        blocks.append(words)
    return blocks

# 扩展和压缩部分需要的循环右移函数
def rotr(x, n):
    return ((x >> n) | (x << (32 - n))) & 0xFFFFFFFF

# 用于压缩的公式
def ch(x, y, z):
    return (x & y) ^ (~x & z)

def maj(x, y, z):
    return (x & y) ^ (x & z) ^ (y & z)

def sigma0(x):
    return rotr(x, 2) ^ rotr(x, 13) ^ rotr(x, 22)

def sigma1(x):
    return rotr(x, 6) ^ rotr(x, 11) ^ rotr(x, 25)

# 对16个32位字进行拓展，拓展后直接进行压缩
def message_expansion(M):
    if len(M) != 16:
        raise ValueError("Exactly 16 words are required")
    W = M[:]  # 复制前16个字
    for i in range(16, 64):
        s0 = rotr(W[i-15], 7) ^ rotr(W[i-15], 18) ^ (W[i-15] >> 3)
        s1 = rotr(W[i-2], 17) ^ rotr(W[i-2], 19) ^ (W[i-2] >> 10)
        val = (W[i-16] + s0 + W[i-7] + s1) & 0xFFFFFFFF
        W.append(val)
    return W

# 处理一个块（64字节）：
# h : 当前哈希值，长度为8的列表，每个元素为32位整数，第一次传入是一个默认哈希值，之后传入的哈希值是上一次运算的结果
# M : 当前块的16个32位字（大端序）
# 返回新的8个32位字
def process_block(h, M):
    # 轮常数K
    K = [
        0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
        0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
        0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
        0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
        0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
        0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
        0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
        0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2
    ]

    # 消息扩展
    W = message_expansion(M)   # 64个字

    # 初始化工作变量
    a, b, c, d, e, f, g, h_val = h  # h_val 对应工作变量 h

    # 64轮压缩
    for i in range(64):
        T1 = (h_val + sigma1(e) + ch(e, f, g) + K[i] + W[i]) & 0xFFFFFFFF
        T2 = (sigma0(a) + maj(a, b, c)) & 0xFFFFFFFF
        h_val = g
        g = f
        f = e
        e = (d + T1) & 0xFFFFFFFF
        d = c
        c = b
        b = a
        a = (T1 + T2) & 0xFFFFFFFF

    # 更新哈希值
    new_h = [
        (h[0] + a) & 0xFFFFFFFF,
        (h[1] + b) & 0xFFFFFFFF,
        (h[2] + c) & 0xFFFFFFFF,
        (h[3] + d) & 0xFFFFFFFF,
        (h[4] + e) & 0xFFFFFFFF,
        (h[5] + f) & 0xFFFFFFFF,
        (h[6] + g) & 0xFFFFFFFF,
        (h[7] + h_val) & 0xFFFFFFFF
    ]
    return new_h

def get_final_hash(blocks):
    H = [
    0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a,
    0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19
    ]

    # 循环处理块最终得到哈希
    for block in blocks:
        H = process_block(H, block)
    return H

# 对32字节的SHA256哈希值进行PKCS#1 v1.5签名填充，返回与RSA模长等长的字节串。
def pkcs1_v1_5_pad_for_signing(sha256_hash: bytes, key_length_bytes: int = 256) -> bytes:
    # 构建 DigestInfo（ASN.1 结构）
    # SHA256 的 DigestInfo 前缀（固定19字节）
    digest_info_prefix = bytes.fromhex(
        "30 31 30 0d 06 09 60 86 48 01 65 03 04 02 01 05 00 04 20"
    )
    digest_info = digest_info_prefix + sha256_hash
    # 此时 digest_info 长度为 19 + 32 = 51 字节

    # 计算填充字符串长度
    # 结构：0x00 || 0x01 || PS || 0x00 || DigestInfo
    # PS 由全 0xFF 组成，
    ps_len = key_length_bytes - 3 - len(digest_info)  # 需要256 - 3 - 51 = 202个PS

    if ps_len < 0:
        raise ValueError("Too short key")

    # 组装最终数据块
    padded_sign = (
        b'\x00\x01' +               # 块类型和起始位
        b'\xff' * ps_len +          # 填充字符串
        b'\x00' +                   # 分隔符
        digest_info                 # 实际签名数据
    )

    return padded_sign

# 使用RSA私钥 (n, d) 对填充后的消息进行签名。
def rsa_sign(padded_sign: bytes, n: int, d: int) -> bytes:

    k = len(padded_sign)  # 模长的字节数
    # 将填充消息转换为整数
    m_int = int.from_bytes(padded_sign, byteorder='big')
    # 模幂运算：签名 = m^d mod n
    s_int = pow(m_int, d, n)
    # 将签名整数转换回固定长度的字节串（大端序，左侧补零至k字节）
    signature = s_int.to_bytes(k, byteorder='big')
    return signature

def get_cert_der(tbs_der,ori_sign):
    # signatureAlgorithm的DER共15字节，对于每一种算法这一段是固定的
    sig_algo_der = bytes.fromhex(
        "30 0d 06 09 60 86 48 01 65 03 04 02 01 05 00"
    )
    # data 是签名值字节串（如256字节）
    # BIT STRING 内容：一个0x00 + data
    content = b'\x00' + ori_sign
    # 计算长度
    length = len(content)
    if length < 128:
        sig_bitstring_der = b'\x03' + bytes([length]) + content
    else:
        # 长格式：第一个字节最高位1，后7位表示长度字节数
        # 这里 length 最大可能为256+1=257，需要2个字节表示
        len_bytes = length.to_bytes((length.bit_length() + 7) // 8, 'big')
        sig_bitstring_der = b'\x03' + bytes([0x80 | len(len_bytes)]) + len_bytes + content
    body = b''.join([tbs_der, sig_algo_der, sig_bitstring_der])
    length = len(body)
    if length < 128:
        return b'\x30' + bytes([length]) + body
    else:
        len_bytes = length.to_bytes((length.bit_length() + 7) // 8, 'big')
        return b'\x30' + bytes([0x80 | len(len_bytes)]) + len_bytes + body
