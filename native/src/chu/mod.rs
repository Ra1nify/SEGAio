/// Data structure representing Chusan input state.
#[derive(Debug, Clone, Default)]
pub struct ChusanData {
    pub test:    bool,
    pub service: bool,
    pub air:     [bool; 6],
    pub slider:  [u8; 32],
}

impl ChusanData {
    /// Serialize into a 34-byte binary format (protocol shared with Dart):
    ///   [0]    = flags: bit0 = Test, bit1 = Service
    ///   [1]    = air bits (bit0..bit5 map to air[0]..air[5])
    ///   [2..34] = slider bytes (slider[0]..slider[31])
    /// Dart side: `ChusanGoInject` in `lib/revealer/inject.dart` decodes
    /// exactly this layout (flags byte first, then air byte, then slider).
    /// There is no card/access-code payload in this protocol.
    pub fn serialize(&self) -> Vec<u8> {
        let mut res = vec![0u8; 34];
        if self.test {
            res[0] |= 1 << 0;
        }
        if self.service {
            res[0] |= 1 << 1;
        }
        let mut air_byte: u8 = 0;
        for i in 0..6 {
            if self.air[i] {
                air_byte |= 1 << i;
            }
        }
        res[1] = air_byte;
        res[2..34].copy_from_slice(&self.slider);
        res
    }
}

/// Trait for Chusan protocol parsers.
pub trait ChusanParser: Send {
    /// Minimum raw shared-memory length this parser needs to produce
    /// non-default output. Callers must slice at least this many bytes.
    fn required_len(&self) -> usize;
    fn parse(&self, raw: &[u8]) -> ChusanData;
    fn get_name(&self) -> &'static str;
}

pub mod rustnithm;
pub mod laverita_v2;
pub mod laverita_v3;
pub mod yubideck;
pub mod tasoller_p;
pub mod tasoller_v1;
pub mod tasoller_v2;

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn serialize_bit_layout() {
        let mut data = ChusanData::default();
        data.test = true;
        data.service = false;
        data.air = [true, false, true, false, false, true];
        for i in 0..32 {
            data.slider[i] = (i + 1) as u8;
        }

        let bytes = data.serialize();
        assert_eq!(bytes.len(), 34);
        // [0] flags: bit0 test, bit1 service
        assert_eq!(bytes[0], 0b01);
        // [1] air bits 0, 2, 5
        assert_eq!(bytes[1], 0b1010_0101 & 0x3F);
        // [2..34] slider verbatim
        assert_eq!(&bytes[2..34], &data.slider[..]);
    }

    #[test]
    fn serialize_service_bit() {
        let mut data = ChusanData::default();
        data.service = true;
        let bytes = data.serialize();
        assert_eq!(bytes[0], 0b10);
        assert_eq!(bytes[1], 0);
    }

    #[test]
    fn rustnithm_parse_key_fields() {
        let parser = rustnithm::RustnithmParser;
        assert_eq!(parser.required_len(), 136);

        let mut raw = vec![0u8; 136];
        // air[0..6] as per-byte flags
        raw[0] = 1;
        raw[2] = 0xFF;
        raw[5] = 7;
        // slider = raw[6..38]
        for i in 0..32 {
            raw[6 + i] = (i + 10) as u8;
        }
        raw[134] = 1; // test
        raw[135] = 0; // service

        let data = parser.parse(&raw);
        assert_eq!(data.air, [true, false, true, false, false, true]);
        assert_eq!(data.slider[0], 10);
        assert_eq!(data.slider[31], 41);
        assert!(data.test);
        assert!(!data.service);

        // Too-short input yields default (all-zero) data.
        let short = parser.parse(&raw[..135]);
        assert!(!short.test);
        assert_eq!(short.slider, [0u8; 32]);
    }

    #[test]
    fn laverita_parse_key_fields() {
        let parser = laverita_v3::LaveritaV3Parser;
        assert_eq!(parser.required_len(), 34);

        let mut raw = vec![0u8; 34];
        // raw[0]: bit6 = test, bit7 = service, bits0..5 = beams in swapped
        // adjacent-pair order. mixed=0b000001 -> beams=0b000010 (air[1]).
        raw[0] = (1 << 6) | 0b000001;
        // slider_raw = raw[2..34]; even i -> target 30-i, odd i -> 32-i.
        for i in 0..32 {
            raw[2 + i] = (i + 1) as u8;
        }

        let data = parser.parse(&raw);
        assert!(data.test);
        assert!(!data.service);
        assert_eq!(data.air, [false, true, false, false, false, false]);
        assert_eq!(data.slider[30], 1); // i=0
        assert_eq!(data.slider[31], 2); // i=1
        assert_eq!(data.slider[0], 31); // i=30 -> 30-30=0
        assert_eq!(data.slider[1], 32); // i=31 -> 32-31=1
    }
}
